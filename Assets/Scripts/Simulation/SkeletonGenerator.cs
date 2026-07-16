using System.Collections.Generic;
using UnityEngine;

public class SimEnvironment
{
    public Vector3 TargetPosition;
    public bool IsThreat;
}

public class SimPlantState
{
    public PlantDNA DNA;
    public Vector3 Position;
    public float Age;
    public float MaxAge;
    public float GrowthScale;
    public float Water;
    public float Sunlight;

    public void UpdateSimulation(float dt)
    {
        Age += dt;
        float maturity = Mathf.Clamp01(Age / MaxAge);
        GrowthScale = Mathf.Lerp(0.1f, 1.0f, maturity);
    }
}

public class SimCreatureState
{
    public AnimalDNA DNA;
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Velocity;
    
    // Phase 1 & 2: Granular Masses
    public float Mass;
    public float MuscleMass;
    public float FatMass;
    public float ArmorMass;
    public float FeatureMass;
    
    // Phase 3: Skin Biometrics (Display & Defense)
    public float CamouflageRating;
    public float WarningRating;
    public float Attractiveness;

    // Phase 4: Organ Biometrics
    public float VisionRange;
    public float HearingRange;
    public float BiteDamage;
    
    // Phase 5: Brain & Biometrics
    public float Energy = 100f;
    public float Health = 100f;
    public float Age = 0f;
    public float Pain = 0f;
    public float SimTime = 0f;
    public float[] BrainNodes;
    public float[] Hormones;

    public Vector3 CenterOfMass;
    public float BoundingRadius;
    public SimBone RootBone;
    public float WalkSpeed; // This acts as Base/Max speed
    public float CurrentSpeed;
    public float TurnSpeed;
    public float StepDistance;
    public float StepHeight;
    public float EnergyCost;
    public float Heading;

    public void InitializeBrain()
    {
        if (DNA.Brain.Nodes == null) return;
        BrainNodes = new float[DNA.Brain.Nodes.Count];
        Hormones = new float[System.Enum.GetValues(typeof(HormoneType)).Length];
    }

    public void UpdateBrain(float dt, SimEnvironment env)
    {
        if (DNA.Brain.Nodes == null || DNA.Brain.Synapses == null) return;
        if (BrainNodes == null || BrainNodes.Length != DNA.Brain.Nodes.Count) InitializeBrain();

        float[] nextNodes = new float[BrainNodes.Length];

        // 1. Process Sensors 
        for (int i = 0; i < DNA.Brain.Nodes.Count; i++)
        {
            var node = DNA.Brain.Nodes[i];
            if (node.Type == NodeType.Sensor)
            {
                if (node.SubType == (int)SensorType.Constant) nextNodes[i] = node.BaseValue;
                else if (node.SubType == (int)SensorType.Energy) nextNodes[i] = Energy / 100f;
                else if (node.SubType == (int)SensorType.Health) nextNodes[i] = Health / 100f;
                else if (node.SubType == (int)SensorType.Pain) nextNodes[i] = Pain;
                else if (node.SubType == (int)SensorType.Velocity) nextNodes[i] = CurrentSpeed / Mathf.Max(0.1f, WalkSpeed);
                else if (node.SubType == (int)SensorType.Time) nextNodes[i] = SimTime;
                else if (env != null)
                {
                    float dist = Vector3.Distance(Position, env.TargetPosition);
                    
                    if (node.SubType == (int)SensorType.Vision)
                    {
                        if (dist < VisionRange) nextNodes[i] = 1f - (dist / VisionRange);
                        else nextNodes[i] = 0f;
                    }
                    if (node.SubType == (int)SensorType.Smell)
                    {
                        if (dist < VisionRange * 2f) nextNodes[i] = 1f - (dist / (VisionRange * 2f));
                        else nextNodes[i] = 0f;
                    }
                    if (node.SubType == (int)SensorType.TargetAngle)
                    {
                        Vector3 dir = (env.TargetPosition - Position).normalized;
                        float angle = Vector3.SignedAngle(Rotation * Vector3.forward, dir, Vector3.up);
                        nextNodes[i] = Mathf.Clamp(angle / 90f, -1f, 1f); // -1 (left) to 1 (right)
                    }
                }
            }
        }

        // 2. Evaluate Block-Coding Logic (Math, Actuators, Memories) 
        // Zero GC Allocation logic
        for (int i = 0; i < DNA.Brain.Nodes.Count; i++)
        {
            var node = DNA.Brain.Nodes[i];
            if (node.Type != NodeType.Sensor)
            {
                int inputCount = 0;
                float sum = 0f;
                float prod = 1f;
                float min = float.MaxValue;
                float max = float.MinValue;

                for (int s = 0; s < DNA.Brain.Synapses.Count; s++)
                {
                    var syn = DNA.Brain.Synapses[s];
                    if (syn.TargetNodeID == i && syn.SourceNodeID >= 0 && syn.SourceNodeID < BrainNodes.Length)
                    {
                        float val = BrainNodes[syn.SourceNodeID] * syn.Weight;
                        sum += val;
                        prod *= val;
                        if (val < min) min = val;
                        if (val > max) max = val;
                        inputCount++;
                    }
                }

                float output = 0f;
                if (inputCount > 0)
                {
                    if (node.Type == NodeType.Math)
                    {
                        switch ((MathType)node.SubType)
                        {
                            case MathType.Linear:
                            case MathType.Add:
                                output = sum;
                                break;
                            case MathType.Multiply:
                                output = prod;
                                break;
                            case MathType.Min:
                                output = min;
                                break;
                            case MathType.Max:
                                output = max;
                                break;
                            case MathType.Sigmoid:
                                output = 1f / (1f + Mathf.Exp(-sum));
                                break;
                            case MathType.Tanh:
                                output = (float)System.Math.Tanh(sum);
                                break;
                            case MathType.Relu:
                                output = Mathf.Max(0, sum);
                                break;
                            case MathType.Invert:
                                output = 1f - Mathf.Clamp01(sum);
                                break;
                            case MathType.Threshold:
                                output = sum > node.BaseValue ? 1f : 0f;
                                break;
                            case MathType.Sine:
                                output = Mathf.Sin(sum);
                                break;
                        }
                    }
                    else
                    {
                        output = sum;
                        
                        if (node.Type == NodeType.Memory)
                        {
                            // Blend previous state smoothly
                            output = Mathf.Lerp(BrainNodes[i], output, 0.1f);
                        }
                    }
                }
                else if (node.Type == NodeType.Memory)
                {
                    // Memory decays slowly if it loses input
                    output = BrainNodes[i] * 0.99f;
                }
                
                nextNodes[i] = output;
            }
        }

        BrainNodes = nextNodes;

        // 3. Evaluate Actuators and Hormones output impacts on creature state
        float moveCmd = 0f;
        float turnCmd = 0f;

        for (int i = 0; i < DNA.Brain.Nodes.Count; i++)
        {
            var node = DNA.Brain.Nodes[i];
            if (node.Type == NodeType.Actuator)
            {
                if (node.SubType == (int)ActuatorType.Move) moveCmd += BrainNodes[i];
                if (node.SubType == (int)ActuatorType.Turn) turnCmd += BrainNodes[i];
            }
            else if (node.Type == NodeType.Hormone)
            {
                int hType = node.SubType;
                if (hType >= 0 && hType < Hormones.Length)
                {
                    // Smoothly adjust internal hormone level
                    Hormones[hType] = Mathf.Lerp(Hormones[hType], Mathf.Clamp01(BrainNodes[i]), dt * 2f);
                }
            }
        }

        float adrenaline = Hormones[(int)HormoneType.Adrenaline];
        float fear = Hormones[(int)HormoneType.Fear];
        float aggression = Hormones[(int)HormoneType.Aggression];
        
        // Adrenaline & Aggression physically boost the top walking speed threshold
        float maxSpeed = Mathf.Max(WalkSpeed, 0.5f) * (1f + adrenaline * 0.8f + aggression * 0.4f);
        CurrentSpeed = Mathf.Clamp(moveCmd, -0.5f, 1f) * maxSpeed;
        
        // Lowered multiplier from 50f to 25f so the T-Rex doesn't death-spiral past its target
        Heading += Mathf.Clamp(turnCmd, -1f, 1f) * TurnSpeed * dt * 25f * (1f + fear * 0.5f);
    }

    public void UpdateSimulation(float dt, SimEnvironment env = null)
    {
        SimTime += dt;
        
        if (DNA.Brain.Nodes != null && DNA.Brain.Nodes.Count > 0)
        {
            UpdateBrain(dt, env);
            Rotation = Quaternion.Euler(0, Heading, 0);
            Velocity = Rotation * Vector3.forward * CurrentSpeed;
            Position += Velocity * dt;
            
            // Dynamic energy consumption based on baseline costs plus actual activity
            Energy -= (CurrentSpeed * 0.5f + 0.1f) * dt;
            if (Energy < 0f) Energy = 0f;
        }
        else
        {
            // Default Phase 1-4 behavior (always walk forward)
            CurrentSpeed = WalkSpeed;
            Heading += TurnSpeed * dt;
            Rotation = Quaternion.Euler(0, Heading, 0);
            Velocity = Rotation * Vector3.forward * CurrentSpeed;
            Position += Velocity * dt;
        }
    }
}

public class SimBone
{
    public string Name;
    public LimbType Type;
    public Vector3 LocalPosition;
    public Quaternion LocalRotation;
    public float Length;
    public SimBone Parent;
    public List<SimBone> Children = new List<SimBone>();
    public bool IsEndEffector => Children.Count == 0;
}

public static class SkeletonGenerator
{
    public static SimCreatureState GenerateCreatureState(AnimalDNA dna, Vector3 startPos)
    {
        SimBone root = GenerateSkeleton(dna.BodyPlan);
        SimCreatureState state = new SimCreatureState
        {
            DNA = dna,
            RootBone = root,
            Position = startPos,
            Rotation = Quaternion.identity,
            Heading = 0f,
            Energy = 100f,
            Health = 100f
        };
        CalculateBiometrics(state, dna);
        state.InitializeBrain();
        return state;
    }

    private static void CalculateBiometrics(SimCreatureState state, AnimalDNA dna)
    {
        float totalBoneLength = CalculateTotalBoneLength(state.RootBone);
        
        // --- PHASE 2: Tissue Masses ---
        state.MuscleMass = dna.Tissue.MuscleMass;
        state.FatMass = dna.Tissue.FatMass;
        state.ArmorMass = dna.Tissue.ArmorMass;
        
        float featureVol = 0f;
        if (dna.Features.Type != SurfaceFeatureType.None)
            featureVol = dna.Features.Density * dna.Features.Length * dna.Features.Thickness * totalBoneLength * 2f;
        state.FeatureMass = featureVol;

        float baseMass = totalBoneLength * 8f;
        state.Mass = baseMass + state.MuscleMass + state.FatMass + state.ArmorMass + state.FeatureMass;
        
        // --- PHASE 3: Coloration Effects (Aposematism & Display) ---
        float colorContrast = Vector4.Distance(dna.Skin.PrimaryColor, dna.Skin.SecondaryColor);
        state.WarningRating = colorContrast * 10f; 
        
        float brightness = (dna.Skin.PrimaryColor.r + dna.Skin.PrimaryColor.g + dna.Skin.PrimaryColor.b) / 3f;
        state.Attractiveness = brightness * 15f; 
        
        // --- PHASE 4: Organ Functionality ---
        state.VisionRange = 0f;
        state.HearingRange = 0f;
        state.BiteDamage = 0f;

        if (dna.Organs != null)
        {
            foreach (var organ in dna.Organs)
            {
                float surfaceArea = organ.MorphWidth * organ.MorphLength;
                
                if (organ.Type == OrganType.Eye) state.VisionRange += 10f * surfaceArea;
                if (organ.Type == OrganType.Ear) state.HearingRange += 20f * surfaceArea;
                if (organ.Type == OrganType.Mouth) state.BiteDamage += 15f * organ.MorphSharpness * surfaceArea;
            }
        }

        // --- PHASE 1: Locomotion & Physics ---
        List<Vector3> allPoints = new List<Vector3>();
        ComputeModelSpace(state.RootBone, Vector3.zero, Quaternion.identity, allPoints);
        Vector3 com = Vector3.zero;
        foreach (var pt in allPoints) com += pt;
        if (allPoints.Count > 0) com /= allPoints.Count;
        state.CenterOfMass = com;
        
        float maxDistSq = 0f;
        foreach (var pt in allPoints)
        {
            float distSq = (pt - com).sqrMagnitude;
            if (distSq > maxDistSq) maxDistSq = distSq;
        }
        state.BoundingRadius = Mathf.Sqrt(maxDistSq);
        
        List<SimBone> legs = new List<SimBone>();
        FindEndEffectorsOfType(state.RootBone, LimbType.Leg, legs);
        float maxLegLength = 0.1f;
        float avgLegLength = 0.1f;
        if (legs.Count > 0)
        {
            float sum = 0f;
            foreach (var leg in legs)
            {
                float len = CalculateChainLength(leg);
                if (len > maxLegLength) maxLegLength = len;
                sum += len;
            }
            avgLegLength = sum / legs.Count;
        }
        
        state.StepDistance = Mathf.Clamp(avgLegLength * 0.6f, 0.2f, 2.0f);
        state.StepHeight = avgLegLength * 0.25f;
        
        float bodyLength = (dna.BodyPlan.SpineSegments * dna.BodyPlan.SpineSegmentLength) + (dna.BodyPlan.TailSegments * dna.BodyPlan.TailSegmentLength);
        if (bodyLength < 0.1f) bodyLength = 0.1f;
        
        float baseSpeed = (avgLegLength * 1.0f) + (bodyLength * 0.2f);
        float legCountMultiplier = 1f + (legs.Count * 0.05f);
        float muscleBonus = 1f + (state.MuscleMass * 0.1f);
        float weightPenalty = Mathf.Clamp01(1f - ((state.FatMass + state.ArmorMass + state.FeatureMass) * 0.02f));
        
        state.WalkSpeed = Mathf.Max(0.5f, baseSpeed * legCountMultiplier * muscleBonus * weightPenalty * 0.6f);
        state.TurnSpeed = 15f / (1f + state.BoundingRadius * 2f);
        
        float postureCost = 0f;
        if (legs.Count == 2)
        {
            float frontMass = dna.BodyPlan.SpineSegments * dna.BodyPlan.SpineSegmentLength;
            float rearMass = dna.BodyPlan.TailSegments * dna.BodyPlan.TailSegmentLength;
            float balanceRatio = Mathf.Abs(frontMass - rearMass);
            float horizontalPenalty = (90f - dna.BodyPlan.PosturePitch) / 90f;
            postureCost = balanceRatio * horizontalPenalty * 15f;
        }
        else if (legs.Count > 2)
        {
            float uprightPenalty = dna.BodyPlan.PosturePitch / 90f;
            postureCost = uprightPenalty * 20f;
        }
        
        state.EnergyCost = (state.Mass * 0.2f) + (state.WalkSpeed * 2f) + postureCost + (state.MuscleMass * 1.5f);
        state.CurrentSpeed = state.WalkSpeed;
    }

    private static void ComputeModelSpace(SimBone bone, Vector3 parentPos, Quaternion parentRot, List<Vector3> allPoints)
    {
        Vector3 boneStart = parentPos + parentRot * bone.LocalPosition;
        Quaternion boneRot = parentRot * bone.LocalRotation;
        Vector3 boneEnd = boneStart + boneRot * (Vector3.forward * bone.Length);
        allPoints.Add(boneStart);
        allPoints.Add(boneEnd);
        foreach (var child in bone.Children) ComputeModelSpace(child, boneStart, boneRot, allPoints);
    }

    private static float CalculateTotalBoneLength(SimBone bone)
    {
        float sum = bone.Length;
        foreach (var child in bone.Children) sum += CalculateTotalBoneLength(child);
        return sum;
    }

    private static void FindEndEffectorsOfType(SimBone bone, LimbType type, List<SimBone> list)
    {
        if (bone.IsEndEffector && bone.Type == type) list.Add(bone);
        foreach (var child in bone.Children) FindEndEffectorsOfType(child, type, list);
    }

    private static float CalculateChainLength(SimBone endEffector)
    {
        float len = 0f;
        SimBone curr = endEffector;
        while (curr != null && !curr.Name.Contains("Spine_") && curr.Parent != null)
        {
            len += curr.Length;
            curr = curr.Parent;
        }
        return len;
    }

    public static SimBone GenerateSkeleton(BodyPlanDNA dna)
    {
        SimBone root = new SimBone
        {
            Name = "Spine_0 (Root)", Type = LimbType.Leg,
            LocalPosition = Vector3.zero, LocalRotation = Quaternion.identity,
            Length = dna.SpineSegmentLength
        };
        
        List<SimBone> spineBones = new List<SimBone> { root };
        SimBone currentSpine = root;
        
        for (int i = 1; i < dna.SpineSegments; i++)
        {
            SimBone nextSpine = new SimBone
            {
                Name = $"Spine_{i}", Type = LimbType.Leg,
                LocalPosition = new Vector3(0, 0, currentSpine.Length), LocalRotation = Quaternion.identity,
                Length = dna.SpineSegmentLength
            };
            currentSpine.Children.Add(nextSpine);
            nextSpine.Parent = currentSpine;
            spineBones.Add(nextSpine);
            currentSpine = nextSpine;
        }
        
        SimBone lastSpine = spineBones[spineBones.Count - 1];
        SimBone currentTail = lastSpine;
        
        for (int i = 1; i <= dna.TailSegments; i++)
        {
            SimBone nextTail = new SimBone
            {
                Name = $"Tail_{i}", Type = LimbType.Tail,
                LocalPosition = (i == 1) ? Vector3.zero : new Vector3(0, 0, currentTail.Length),
                LocalRotation = (i == 1) ? Quaternion.Euler(0, 180, 0) : Quaternion.identity,
                Length = dna.TailSegmentLength
            };
            currentTail.Children.Add(nextTail);
            nextTail.Parent = currentTail;
            currentTail = nextTail;
        }
        
        if (dna.Limbs != null)
        {
            foreach (var limbDna in dna.Limbs)
            {
                int segmentIndex = Mathf.Clamp(limbDna.AttachedSegmentIndex, 0, spineBones.Count - 1);
                SimBone attachBone = spineBones[segmentIndex];
                string baseName = limbDna.Type.ToString();
                bool isCentral = (limbDna.Type == LimbType.Head || limbDna.AttachmentSpacing == 0f);

                if (isCentral)
                {
                    GenerateLimbBranch(limbDna, attachBone, baseName, Quaternion.Euler(limbDna.Pitch, limbDna.Yaw, limbDna.Roll), Vector3.zero);
                    continue; 
                }
                
                switch (dna.Symmetry)
                {
                    case SymmetryType.Bilateral:
                        GenerateLimbBranch(limbDna, attachBone, "L_" + baseName, Quaternion.Euler(limbDna.Pitch, limbDna.Yaw, limbDna.Roll), new Vector3(-limbDna.AttachmentSpacing * 0.5f, 0, 0));
                        GenerateLimbBranch(limbDna, attachBone, "R_" + baseName, Quaternion.Euler(limbDna.Pitch, -limbDna.Yaw, -limbDna.Roll), new Vector3(limbDna.AttachmentSpacing * 0.5f, 0, 0));
                        break;
                    case SymmetryType.Radial:
                        for (int r = 0; r < dna.RadialCount; r++)
                        {
                            Quaternion radialRot = Quaternion.Euler(0, (360f / dna.RadialCount) * r, 0);
                            Quaternion finalRot = radialRot * Quaternion.Euler(limbDna.Pitch, limbDna.Yaw, limbDna.Roll);
                            Vector3 offset = radialRot * new Vector3(0, 0, limbDna.AttachmentSpacing);
                            GenerateLimbBranch(limbDna, attachBone, $"{baseName}_{r}", finalRot, offset);
                        }
                        break;
                    case SymmetryType.Asymmetrical:
                        GenerateLimbBranch(limbDna, attachBone, baseName, Quaternion.Euler(limbDna.Pitch, limbDna.Yaw, limbDna.Roll), Vector3.zero);
                        break;
                }
            }
        }
        return root;
    }

    private static void GenerateLimbBranch(LimbDNA limbDna, SimBone parentBone, string prefix, Quaternion rootRot, Vector3 rootOffset)
    {
        SimBone currentParent = parentBone;
        for (int i = 0; i < limbDna.JointCount; i++)
        {
            float len = (limbDna.BoneLengths != null && i < limbDna.BoneLengths.Length) ? limbDna.BoneLengths[i] : 1.0f;
            Quaternion localRot = Quaternion.identity;
            Vector3 localPos = new Vector3(0, 0, currentParent.Length);
            
            if (i == 0)
            {
                localRot = rootRot;
                localPos = rootOffset;
            }
            
            SimBone joint = new SimBone
            {
                Name = $"{prefix}_J{i}", Type = limbDna.Type,
                LocalPosition = localPos, LocalRotation = localRot, Length = len
            };
            
            currentParent.Children.Add(joint);
            joint.Parent = currentParent;
            currentParent = joint;
        }
        
        if (limbDna.ChildLimbs != null)
        {
            foreach (var childLimb in limbDna.ChildLimbs)
                GenerateLimbBranch(childLimb, currentParent, $"{prefix}_Sub", Quaternion.Euler(childLimb.Pitch, childLimb.Yaw, childLimb.Roll), Vector3.zero);
        }
    }
}
