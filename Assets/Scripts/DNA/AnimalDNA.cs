using System.Collections.Generic;
using UnityEngine;

public enum SymmetryType { Bilateral, Radial, Asymmetrical }
public enum LimbType { Leg, Manipulator, Horn, Tentacle, Tail, Head, Fin, Flipper }
public enum BodyRegionType { Head, Neck, Thorax, Abdomen, Tail, Limb }
public enum TissueType { Soft, Muscle, Cartilage, Bone, Chitin, Keratin }
public enum SurfaceFeatureType { None, Fur, Feather, Scale, Spike, Plate, Ridge, Frill }

public enum OrganType
{
    None, Eye, Mouth, Ear, Nose, Antenna, Stinger, Lure, Gills
}

public enum NodeType { Sensor, Math, Memory, Hormone, Actuator }
public enum SensorType { Vision, Smell, Hearing, Energy, TargetAngle, Constant, Pain, Velocity, Time, Health }
public enum MathType { Linear, Sigmoid, Tanh, Relu, Invert, Threshold, Sine, Add, Multiply, Min, Max }
public enum ActuatorType { Move, Turn, Bite, Vocalize, Mate, Eat, Flee, Swim }
public enum HormoneType { Adrenaline, Fear, Aggression, MatingDrive }

[System.Serializable]
public struct LimbDNA
{
    public LimbType Type;
    public int AttachedSegmentIndex;
    public int JointCount;
    public float[] BoneLengths;
    public float Pitch;
    public float Yaw;
    public float Roll;
    public float AttachmentSpacing;
    public List<LimbDNA> ChildLimbs;

    public LimbDNA Clone()
    {
        LimbDNA clone = this;
        if (BoneLengths != null) clone.BoneLengths = (float[])BoneLengths.Clone();
        if (ChildLimbs != null)
        {
            clone.ChildLimbs = new List<LimbDNA>();
            foreach (var child in ChildLimbs) clone.ChildLimbs.Add(child.Clone());
        }
        return clone;
    }
}

[System.Serializable]
public struct BodyPlanDNA
{
    public SymmetryType Symmetry;
    public int RadialCount;
    public int SpineSegments;
    public float SpineSegmentLength;
    public int TailSegments;
    public float TailSegmentLength;
    public float PosturePitch;
    public float SpineStiffness;
    public List<LimbDNA> Limbs;

    public BodyPlanDNA Clone()
    {
        BodyPlanDNA clone = this;
        if (Limbs != null)
        {
            clone.Limbs = new List<LimbDNA>();
            foreach (var limb in Limbs) clone.Limbs.Add(limb.Clone());
        }
        return clone;
    }
}

[System.Serializable]
public struct BodyRegionDNA
{
    public BodyRegionType RegionType;
    public float RelativeSize;
    public float GrowthPriority;
    public float GrowthRate;
    public float GrowthDuration;
}

[System.Serializable]
public struct MorphogenesisDNA
{
    public List<BodyRegionDNA> Regions;
    public float GlobalGrowthRate;
    public float MaturityAge;

    public MorphogenesisDNA Clone()
    {
        MorphogenesisDNA clone = this;
        if (Regions != null)
        {
            // BodyRegionDNA is a pure value struct, so shallow list copy is safe
            clone.Regions = new List<BodyRegionDNA>(Regions);
        }
        return clone;
    }
}

[System.Serializable]
public struct TissueDNA
{
    public float MuscleMass;
    public float FatMass;
    public float ArmorMass;
    public TissueType TissueType;
}

[System.Serializable]
public struct SurfaceFeatureDNA
{
    public SurfaceFeatureType Type;
    public float Density;
    public float Length;
    public float Thickness;
    public float Distribution;
}

[System.Serializable]
public struct MembraneDNA
{
    public float WebbingAmount;
    public float Elasticity;
    public float Thickness;
}

[System.Serializable]
public struct OrganDNA
{
    public OrganType Type;
    public string PrefabID;
    public string AttachedBoneName;
    public int AttachedSegmentIndex;
    public float NormalizedAttachment; // 0.0 = base of bone, 1.0 = tip of bone
    public float SurfaceAngleAround;
    public float SurfaceDepth;
    public float MorphWidth;
    public float MorphLength;
    public float MorphSharpness;
}

[System.Serializable]
public struct SkinDNA
{
    public string PatternName;
    public Color PrimaryColor;
    public Color SecondaryColor;
}

[System.Serializable]
public struct NodeDNA
{
    public int ID;
    public NodeType Type;
    public int SubType;
    public float BaseValue; // used for constants or thresholds
    public Vector2 UIDesignPos; // Coordinates for the live Brain Graph visualization
}

[System.Serializable]
public struct SynapseDNA
{
    public int SourceNodeID;
    public int TargetNodeID;
    public float Weight;
}

[System.Serializable]
public struct BrainDNA
{
    public List<NodeDNA> Nodes;
    public List<SynapseDNA> Synapses;

    public BrainDNA Clone()
    {
        BrainDNA clone = this;
        // Nodes and Synapses are pure value structs, shallow list copy safely duplicates them
        if (Nodes != null) clone.Nodes = new List<NodeDNA>(Nodes);
        if (Synapses != null) clone.Synapses = new List<SynapseDNA>(Synapses);
        return clone;
    }
}

[System.Serializable]
public struct AnimalDNA
{
    public int Generation;
    public string Lineage;
    
    public BodyPlanDNA BodyPlan;
    public MorphogenesisDNA Morphogenesis;
    public TissueDNA Tissue;
    public SurfaceFeatureDNA Features;
    public MembraneDNA Membranes;
    public List<OrganDNA> Organs;
    public SkinDNA Skin;
    public BrainDNA Brain;

    public AnimalDNA Clone()
    {
        AnimalDNA clone = new AnimalDNA();
        clone.Generation = Generation;
        clone.Lineage = Lineage;
        
        clone.BodyPlan = BodyPlan.Clone();
        clone.Morphogenesis = Morphogenesis.Clone();
        clone.Tissue = Tissue;
        clone.Features = Features;
        clone.Membranes = Membranes;
        clone.Skin = Skin;
        clone.Brain = Brain.Clone();
        
        if (Organs != null)
        {
            // OrganDNA is a pure value struct (strings are immutable references, so they copy safely)
            clone.Organs = new List<OrganDNA>(Organs);
        }
        
        return clone;
    }
}

[System.Serializable]
public struct PlantDNA
{
    public int MaxDepth;
    public int BranchesPerNode;
    public float BranchAnglePitch;
    public float BranchAngleYaw;
    public float InternodeLength;
    public float LeafSize;
    public float Phototropism;
    public float Gravitropism;
    public Color LeafColor;
    public Color FruitColor;
    public string BarkPattern;
    public string LeafPattern;
}
