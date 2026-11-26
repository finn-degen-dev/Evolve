using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using System.Linq;
using System.Threading.Tasks;

public class EcosystemManager : MonoBehaviour
{
    [Header("Ecosystem Settings")]
    public int PopulationSize = 30;
    public int PlantCount = 60;
    public float GenerationDuration = 60f;
    
    [Tooltip("Multiplier applied to the mutation delta for survivors building the next generation.")]
    public float MutationImpact = 1f;

    [Header("References")]
    public WorldGenerator WorldGen;

    private float _generationTimer = 0f;
    private int _generationCount = 1;

    // Data exposure for UI hooks
    public IReadOnlyList<CreatureAgent> Population => _population;
    public IReadOnlyList<PlantAgent> Flora => _flora;
    public int GenerationCount => _generationCount;
    public float GenerationTimer => _generationTimer;
    public List<float> FitnessHistory = new List<float>();

    // Wraps the abstract creature state with its physical game object dependencies
    public class CreatureAgent
    {
        public SimCreatureState State;
        public SimEnvironment Env;
        public GameObject RootObject;
        public SkeletonVisualizer Visualizer;
        public ProceduralLocomotion Locomotion;
        public CreatureFleshBuilder FleshBuilder;
        public OrganBuilder OrganBuilder;
        public uint CreatureId;
    }

    // Wraps the abstract plant state with its visualizer
    public class PlantAgent
    {
        public SimPlantState State;
        public GameObject RootObject;
        public PlantVisualizer Visualizer;
        public uint PlantId;
    }

    private List<CreatureAgent> _population = new List<CreatureAgent>();
    private List<PlantAgent> _flora = new List<PlantAgent>();
    
    private Dictionary<string, SkinProfile> _loadedSkins = new Dictionary<string, SkinProfile>();
    private Dictionary<string, FloraProfile> _loadedFlora = new Dictionary<string, FloraProfile>();

    private bool _isReady = false;
    private bool _assetsLoaded = false;
    private bool _isUnderwaterCullingActive = false;
    private float _waterLevel = 0f;

    async void Start()
    {
        HexGridVisualizer.OnUnderwaterToggled += HandleUnderwaterToggled;

        // Load visual profiles seamlessly for dynamic procedural assembly
        var skinHandle = Addressables.LoadAssetsAsync<SkinProfile>("CreatureSkins", profile => {
            if (profile != null) _loadedSkins[profile.name] = profile;
        });
        
        var floraHandle = Addressables.LoadAssetsAsync<FloraProfile>("FloraProfiles", profile => {
            if (profile != null) _loadedFlora[profile.name] = profile;
        });
        
        await Task.WhenAll(skinHandle.Task, floraHandle.Task);
        _assetsLoaded = true;
    }

    private void OnDestroy()
    {
        HexGridVisualizer.OnUnderwaterToggled -= HandleUnderwaterToggled;
    }

    public async void InitializeEcosystem()
    {
        if (WorldGen == null || WorldGen.gridData == null || WorldGen.gridData.cells.Count == 0)
        {
            Debug.LogError("EcosystemManager requires a generated WorldGrid to initialize.");
            return;
        }

        while (!_assetsLoaded) await Task.Yield();

        SpawnFlora();
        SpawnInitialGeneration();
        _isReady = true;
    }

    void Update()
    {
        if (!_isReady) return;

        _generationTimer += Time.deltaTime;
        
        // 1. Update Flora Growth
        foreach (var plant in _flora)
        {
            float oldScale = plant.State.GrowthScale;
            plant.State.UpdateSimulation(Time.deltaTime * 0.2f);
            
            // Rebuild mesh only if it grew significantly
            if (plant.State.GrowthScale - oldScale > 0.05f)
            {
                plant.Visualizer.BuildPlant(plant.State.DNA, plant.State.GrowthScale, plant.PlantId);
            }
        }

        // 2. Update Creature Neural Nets & Physics
        int activeCount = 0;
        foreach (var agent in _population)
        {
            if (!agent.State.IsDead)
            {
                // Find nearest plant (Food) to feed into the Neural Network Sensors
                PlantAgent nearestPlant = null;
                float nearestDistSq = float.MaxValue;
                
                foreach (var plant in _flora)
                {
                    // Only care about plants that are mature enough to eat
                    if (plant.State.GrowthScale < 0.3f) continue; 

                    float distSq = (plant.State.Position - agent.State.Position).sqrMagnitude;
                    if (distSq < nearestDistSq)
                    {
                        nearestDistSq = distSq;
                        nearestPlant = plant;
                    }
                }

                if (nearestPlant != null)
                {
                    agent.Env.TargetPosition = nearestPlant.State.Position;
                    if (agent.Locomotion != null) agent.Locomotion.lookTarget = nearestPlant.State.Position;
                    
                    // Eating Logic
                    if (nearestDistSq < 1.0f) // Within ~1 meter
                    {
                        // Harvest biomass! Restore creature, chop down plant
                        agent.State.Energy = Mathf.Min(100f, agent.State.Energy + 40f);
                        nearestPlant.State.Age = 0f; // Reset plant to a sapling
                        nearestPlant.State.GrowthScale = 0.2f;
                        nearestPlant.Visualizer.BuildPlant(nearestPlant.State.DNA, nearestPlant.State.GrowthScale, nearestPlant.PlantId);
                    }
                }

                agent.State.UpdateSimulation(Time.deltaTime, agent.Env);

                if (agent.State.IsDead)
                {
                    agent.RootObject.SetActive(false); // Starved!
                }
                else
                {
                    activeCount++;
                }
            }
        }

        // Advance to next generation if time is up, or if the entire population starved out early
        if (_generationTimer >= GenerationDuration || activeCount == 0)
        {
            EndGenerationAndEvolve();
        }
    }

    private void SpawnFlora()
    {
        PlantDNA basePlant = new PlantDNA { 
            MaxDepth = 3, BranchesPerNode = 3, BranchAnglePitch = 45f, BranchAngleYaw = 120f, 
            InternodeLength = 0.3f, LeafSize = 0.25f, Phototropism = 0.3f, Gravitropism = 0f, 
            LeafColor = new Color(0.2f, 0.6f, 0.1f), BarkPattern = "RoughBark", LeafPattern = "Broadleaf" 
        };

        for (int i = 0; i < PlantCount; i++)
        {
            Vector3 pos = GetRandomLandPosition();
            if (pos == Vector3.zero) continue;

            PlantAgent plant = new PlantAgent();
            plant.PlantId = (uint)Random.Range(1, int.MaxValue);
            plant.State = new SimPlantState { 
                DNA = basePlant, 
                Position = pos, 
                Age = Random.Range(5f, 15f), 
                MaxAge = 15f 
            };
            
            // Force an initial simulation update to set GrowthScale based on the random Age
            plant.State.UpdateSimulation(0.01f);

            plant.RootObject = new GameObject($"ProceduralFlora_{i}");
            plant.RootObject.transform.position = pos;
            plant.RootObject.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            
            // Ensure the root object sits on the exact same layer as creatures so raycasts can ignore it!
            int idLayer = LayerMask.NameToLayer("ID");
            if (idLayer > -1) plant.RootObject.layer = idLayer;
            
            // Add a collider to the root object for the Click Scanner to easily detect!
            SphereCollider pc = plant.RootObject.AddComponent<SphereCollider>();
            pc.radius = 1.0f;
            pc.center = Vector3.up * 1.0f;
            
            IDMapObject rootId = plant.RootObject.AddComponent<IDMapObject>();
            if (rootId != null)
            {
                rootId.groupId = plant.PlantId;
                rootId.setColorsOnStart = false;
            }

            plant.Visualizer = plant.RootObject.AddComponent<PlantVisualizer>();
            foreach(var kvp in _loadedFlora) plant.Visualizer.availableFlora.Add(kvp.Key, kvp.Value);
            
            plant.Visualizer.BuildPlant(plant.State.DNA, plant.State.GrowthScale, plant.PlantId);
            
            _flora.Add(plant);
        }
    }

    private void SpawnInitialGeneration()
    {
        _population.Clear();
        _generationTimer = 0f;

        AnimalDNA ancestorDNA = GetBaseAncestorDNA();

        for (int i = 0; i < PopulationSize; i++)
        {
            // Force heavy mutations on Gen 1 so natural selection has traits to choose from instantly
            AnimalDNA variantDNA = DNAMutator.Mutate(ancestorDNA, 0.5f, 2.0f);
            SpawnAgent(variantDNA, GetRandomLandPosition());
        }

        Debug.Log($"[Ecosystem] Generation {_generationCount} started with {PopulationSize} entities.");
        
        if (_population.Count > 0)
        {
            Debug.Log($"[Ecosystem] Hint: You can find the first creature spawned at World Coordinates: {_population[0].State.Position}");
        }
    }

    private void EndGenerationAndEvolve()
    {
        _isReady = false;

        // 1. Sort Population purely by fitness capability (survival time + successful eating)
        var sortedPop = _population.OrderByDescending(p => p.State.Fitness).ToList();
        
        FitnessHistory.Add(sortedPop[0].State.Fitness);

        // 2. Select top 50% as survivors
        int survivorCount = Mathf.Max(1, PopulationSize / 2);
        List<AnimalDNA> survivors = new List<AnimalDNA>();
        
        for (int i = 0; i < survivorCount; i++)
        {
            survivors.Add(sortedPop[i].State.DNA.Clone());
        }

        // 3. Clear existing physical objects entirely
        foreach (var agent in _population)
        {
            if (agent.RootObject != null)
                Destroy(agent.RootObject);
        }
        _population.Clear();

        // 4. Repopulate! Fill out exactly to PopulationSize
        int parentIndex = 0;
        for (int i = 0; i < PopulationSize; i++)
        {
            AnimalDNA parent = survivors[parentIndex];
            
            // Allow a small chance for the parent to pass completely untampered (Elitism)
            AnimalDNA childDNA = (Random.value < 0.1f) ? parent.Clone() : DNAMutator.Mutate(parent, 0.2f, MutationImpact);
            childDNA.Generation = parent.Generation + 1; // Evolve Generation Counter

            SpawnAgent(childDNA, GetRandomLandPosition());

            parentIndex = (parentIndex + 1) % survivors.Count;
        }

        _generationCount++;
        _generationTimer = 0f;
        _isReady = true;

        Debug.Log($"[Ecosystem] Evaluated Generation. Evolved Generation {_generationCount}. Top Fitness: {sortedPop[0].State.Fitness:F1}");
    }

    private void SpawnAgent(AnimalDNA dna, Vector3 position)
    {
        GameObject creatureObj = new GameObject($"EvolvedCreature_{_population.Count}");
        creatureObj.transform.position = position;

        CreatureAgent agent = new CreatureAgent
        {
            RootObject = creatureObj,
            Env = new SimEnvironment(),
            Visualizer = creatureObj.AddComponent<SkeletonVisualizer>(),
            Locomotion = creatureObj.AddComponent<ProceduralLocomotion>(),
            FleshBuilder = creatureObj.AddComponent<CreatureFleshBuilder>(),
            OrganBuilder = creatureObj.AddComponent<OrganBuilder>(),
            CreatureId = (uint)Random.Range(1, int.MaxValue)
        };

        // Attach ID to root so flesh and organ builders seamlessly pair selection colors/data
        IDMapObject idObj = creatureObj.AddComponent<IDMapObject>();
        if (idObj != null)
        {
            idObj.groupId = agent.CreatureId;
            idObj.setColorsOnStart = false;
        }
        
        // Ensure root objects operate on the correct tracking layer
        int idLayer = LayerMask.NameToLayer("ID");
        if (idLayer > -1) creatureObj.layer = idLayer;

        if (agent.FleshBuilder != null)
        {
            foreach (var kvp in _loadedSkins) agent.FleshBuilder.availableSkins[kvp.Key] = kvp.Value;
        }

        agent.State = SkeletonGenerator.GenerateCreatureState(dna, position);
        if (agent.Locomotion != null)
        {
            agent.Locomotion.posturePitch = dna.BodyPlan.PosturePitch;
            agent.Locomotion.spineStiffness = dna.BodyPlan.SpineStiffness;
        }

        // Ensure the creature has a collider so the Hover Scanner can hit it!
        SphereCollider col = creatureObj.AddComponent<SphereCollider>();
        col.radius = Mathf.Max(agent.State.BoundingRadius, 1f); 
        col.center = Vector3.up * col.radius;

        agent.Visualizer?.BuildSkeletonView(agent.State.RootBone);
        agent.Locomotion?.InitializeLocomotion(agent.State);
        agent.FleshBuilder?.BuildFlesh(dna, creatureObj.transform);
        agent.OrganBuilder?.BuildOrgans(dna, creatureObj.transform);

        if (_isUnderwaterCullingActive && position.y < _waterLevel)
        {
            creatureObj.SetActive(false);
        }

        _population.Add(agent);
    }

    private Vector3 GetRandomLandPosition()
    {
        if (WorldGen.gridData == null || WorldGen.gridData.cells.Count == 0) return Vector3.zero;

        float actualWaterLevel = WorldGen.heightMultiplier * WorldGen.waterLevel;
        List<HexCell> landCells = WorldGen.gridData.cells.Values.Where(c => c.elevation > actualWaterLevel + 0.5f).ToList();

        if (landCells.Count == 0) return Vector3.zero; // Failsafe

        HexCell randomCell = landCells[Random.Range(0, landCells.Count)];
        Vector3 pos = randomCell.GetWorldPosition(WorldGen.hexOuterRadius);
        pos.y = randomCell.elevation;
        
        return pos;
    }

    private void HandleUnderwaterToggled(bool isUnderwater, float waterLevel)
    {
        _isUnderwaterCullingActive = isUnderwater;
        _waterLevel = waterLevel;

        foreach (var agent in _population)
        {
            if (agent.RootObject == null || agent.State.IsDead) continue;
            bool isUnderwaterCreature = agent.State.Position.y < _waterLevel;
            bool shouldShow = (isUnderwater && isUnderwaterCreature) || (!isUnderwater && !isUnderwaterCreature);
            agent.RootObject.SetActive(shouldShow);
        }
        
        foreach (var plant in _flora)
        {
            if (plant.RootObject == null) continue;
            bool isUnderwaterPlant = plant.State.Position.y < _waterLevel;
            bool shouldShow = (isUnderwater && isUnderwaterPlant) || (!isUnderwater && !isUnderwaterPlant);
            plant.RootObject.SetActive(shouldShow);
        }
    }

    // The Primordial Ancestor. Simple neural net that converts target angle into turning, and constantly walks forward.
    private AnimalDNA GetBaseAncestorDNA()
    {
        AnimalDNA dna = new AnimalDNA();
        
        dna.Generation = 1;
        dna.Lineage = "Alpha";

        dna.BodyPlan = new BodyPlanDNA 
        { 
            Symmetry = SymmetryType.Bilateral, 
            SpineSegments = 3, SpineSegmentLength = 0.035f, 
            TailSegments = 2, TailSegmentLength = 0.03f, 
            PosturePitch = 10f, SpineStiffness = 0.3f, 
            Limbs = new List<LimbDNA> 
            { 
                new LimbDNA { Type = LimbType.Head, AttachedSegmentIndex = 0, JointCount = 2, BoneLengths = new float[] { 0.03f, 0.03f }, Pitch = -15, Yaw = 0, Roll = 0, AttachmentSpacing = 0f }, 
                new LimbDNA { Type = LimbType.Leg, AttachedSegmentIndex = 2, JointCount = 3, BoneLengths = new float[] { 0.04f, 0.04f, 0.02f }, Pitch = 90, Yaw = -20, Roll = 0, AttachmentSpacing = 0.05f }
            } 
        };
        
        dna.Morphogenesis = new MorphogenesisDNA { GlobalGrowthRate = 1f, Regions = new List<BodyRegionDNA>() };
        dna.Tissue = new TissueDNA { MuscleMass = 2f, FatMass = 0f, ArmorMass = 0f };
        dna.Skin = new SkinDNA { PatternName = "Scales", PrimaryColor = new Color(0.4f, 0.5f, 0.4f, 1f), SecondaryColor = new Color(0.2f, 0.3f, 0.2f, 1f) };
        dna.Organs = new List<OrganDNA> 
        {
            new OrganDNA { Type = OrganType.Eye, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.5f, SurfaceAngleAround = 45, SurfaceDepth = 0.01f, MorphWidth = 0.8f, MorphLength = 0.8f, MorphSharpness = 1.0f },
            new OrganDNA { Type = OrganType.Eye, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.5f, SurfaceAngleAround = -45, SurfaceDepth = 0.01f, MorphWidth = 0.8f, MorphLength = 0.8f, MorphSharpness = 1.0f },
            new OrganDNA { Type = OrganType.Mouth, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.9f, SurfaceAngleAround = 0, SurfaceDepth = 0.02f, MorphWidth = 1.0f, MorphLength = 1.0f, MorphSharpness = 1.0f }
        };

        dna.Brain = new BrainDNA {
            Nodes = new List<NodeDNA> {
                new NodeDNA { ID = 0, Type = NodeType.Sensor, SubType = (int)SensorType.TargetAngle },
                new NodeDNA { ID = 1, Type = NodeType.Math, SubType = (int)MathType.Tanh },
                new NodeDNA { ID = 2, Type = NodeType.Actuator, SubType = (int)ActuatorType.Turn },
                new NodeDNA { ID = 3, Type = NodeType.Actuator, SubType = (int)ActuatorType.Move },
                new NodeDNA { ID = 4, Type = NodeType.Sensor, SubType = (int)SensorType.Constant, BaseValue = 1f }
            },
            Synapses = new List<SynapseDNA> {
                new SynapseDNA { SourceNodeID = 0, TargetNodeID = 1, Weight = 2.0f },  // Look at target
                new SynapseDNA { SourceNodeID = 1, TargetNodeID = 2, Weight = 1.5f },  // Turn towards target
                new SynapseDNA { SourceNodeID = 4, TargetNodeID = 3, Weight = 1.0f }   // Always walk forward
            }
        };

        return dna;
    }
}
