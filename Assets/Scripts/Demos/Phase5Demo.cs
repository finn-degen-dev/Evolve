using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

[RequireComponent(typeof(SkeletonVisualizer))]
[RequireComponent(typeof(ProceduralLocomotion))]
[RequireComponent(typeof(CreatureFleshBuilder))]
[RequireComponent(typeof(OrganBuilder))]
[RequireComponent(typeof(UIDocument))]
public class Phase5Demo : MonoBehaviour
{
    [Header("Demo Settings")]
    public StyleSheet customStyleSheet;
    public Material floorMaterial;

    private SkeletonVisualizer _visualizer;
    private ProceduralLocomotion _locomotion;
    private CreatureFleshBuilder _fleshBuilder;
    private OrganBuilder _organBuilder;

    private SimCreatureState _simState;
    private SimEnvironment _simEnv;
    private GameObject _demoFloor;
    private GameObject _foodTarget;
    private UIDocument _uiDocument;
    private Camera _demoCamera;
    private Label _statsLabel;

    private float _cameraDistance = 12f;
    private float _cameraYaw = 180f;
    private float _cameraPitch = 30f;
    private Vector2 _lastMousePos;

    private Vector3 _foodVelocity;

    async void Start()
    {
        _visualizer = GetComponent<SkeletonVisualizer>();
        _locomotion = GetComponent<ProceduralLocomotion>();
        _fleshBuilder = GetComponent<CreatureFleshBuilder>();
        _organBuilder = GetComponent<OrganBuilder>();
        _uiDocument = GetComponent<UIDocument>();
        _demoCamera = GetComponentInChildren<Camera>();

        if (_demoCamera == null)
        {
            GameObject camObj = new GameObject("DemoCamera");
            camObj.transform.SetParent(this.transform.parent);
            _demoCamera = camObj.AddComponent<Camera>();
            _demoCamera.backgroundColor = new Color(0.1f, 0.15f, 0.2f);
            _demoCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        var handle = Addressables.LoadAssetsAsync<SkinProfile>("CreatureSkins", profile => {
            if (profile != null) _fleshBuilder.availableSkins[profile.name] = profile;
        });
        
        await handle.Task; 

        _simEnv = new SimEnvironment();
        
        BuildUI();
        CreateEnvironment();
        GenerateNeuralCreature();
    }

    private void Update()
    {
        // Dynamic, erratic prey movement
        if (_foodTarget != null)
        {
            float t = Time.time;
            
            // Perlin noise acceleration
            Vector3 randomForce = new Vector3(
                Mathf.PerlinNoise(t * 0.8f, 0) - 0.5f,
                0,
                Mathf.PerlinNoise(0, t * 0.8f) - 0.5f
            ) * 15f;
            
            _foodVelocity += randomForce * Time.deltaTime;
            
            // Elastic pull towards center to keep it in the arena
            Vector3 centerPull = (Vector3.zero - _foodTarget.transform.position) * 0.5f;
            _foodVelocity += centerPull * Time.deltaTime;
            
            // Flee from predator (creature)
            Vector3 fleeVector = _foodTarget.transform.position - transform.position;
            if (fleeVector.sqrMagnitude < 25f)
            {
                _foodVelocity += fleeVector.normalized * (10f * Time.deltaTime);
            }

            _foodVelocity = Vector3.ClampMagnitude(_foodVelocity, 8f);
            _foodTarget.transform.position += _foodVelocity * Time.deltaTime;
            _foodTarget.transform.position = new Vector3(_foodTarget.transform.position.x, 0.5f, _foodTarget.transform.position.z);
            
            _simEnv.TargetPosition = _foodTarget.transform.position;
            _locomotion.lookTarget = _simEnv.TargetPosition; // Feed target to View Layer for IK/Eye tracking
        }

        if (_simState != null)
        {
            _simState.UpdateSimulation(Time.deltaTime, _simEnv);
            if (_statsLabel != null && _simState.BrainNodes != null)
            {
                string brainOutput = "[PHASE 5: NEURAL ACTIVITY]\n\n";
                for (int i = 0; i < _simState.BrainNodes.Length; i++)
                {
                    string nodeType = _simState.DNA.Brain.Nodes[i].Type.ToString();
                    brainOutput += $"Node {i} ({nodeType}): {_simState.BrainNodes[i]:F2}\n";
                }
                
                brainOutput += $"\n[PHYSICS]\n" +
                               $"CURRENT SPEED: {_simState.CurrentSpeed:F2} m/s\n" +
                               $"VISION RANGE: {_simState.VisionRange:F1} m";
                               
                _statsLabel.text = brainOutput;
            }
        }
    }

    private void LateUpdate()
    {
        if (_demoCamera != null && _demoCamera.gameObject.activeInHierarchy)
        {
            if (UnityEngine.InputSystem.Mouse.current != null)
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) _cameraDistance = Mathf.Clamp(_cameraDistance - Mathf.Sign(scroll) * 1.5f, 2f, 40f);
                Vector2 currentMousePos = mouse.position.ReadValue();
                if (mouse.rightButton.wasPressedThisFrame) _lastMousePos = currentMousePos;
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = currentMousePos - _lastMousePos;
                    _cameraYaw += delta.x * 0.3f;
                    _cameraPitch = Mathf.Clamp(_cameraPitch - delta.y * 0.3f, -10f, 85f);
                }
                _lastMousePos = currentMousePos;
            }
            
            Vector3 trackPos = transform.position;
            if (_foodTarget != null) trackPos = Vector3.Lerp(transform.position, _foodTarget.transform.position, 0.3f);
            
            Quaternion rotation = Quaternion.Euler(_cameraPitch, _cameraYaw, 0);
            Vector3 targetCamPos = trackPos + Vector3.up * 1f + rotation * new Vector3(0, 0, -_cameraDistance);
            
            // Smoother camera tracking to handle erratic prey
            _demoCamera.transform.position = Vector3.Lerp(_demoCamera.transform.position, targetCamPos, Time.deltaTime * 3f);
            _demoCamera.transform.LookAt(trackPos + Vector3.up * 1f);
        }
    }

    private void BuildUI()
    {
        var root = _uiDocument.rootVisualElement;
        root.Clear();
        if (customStyleSheet != null) root.styleSheets.Add(customStyleSheet);
        
        VisualElement panel = new VisualElement();
        panel.AddToClassList("content-panel");
        panel.style.position = Position.Absolute; panel.style.top = 20; panel.style.left = 20; panel.style.width = 340;
        panel.style.paddingTop = 20; panel.style.paddingBottom = 20; panel.style.paddingLeft = 20; panel.style.paddingRight = 20;
        panel.style.backgroundColor = new Color(0.1f, 0.12f, 0.15f, 0.9f);
        
        Label title = new Label("PHASE 5: BRAIN & BEHAVIOR");
        title.AddToClassList("panel-header");
        title.style.fontSize = 20;
        title.style.color = Color.white;
        panel.Add(title);
        
        Label desc = new Label("Creature acts purely on neural evaluation. The prey now exhibits panic and evasion.");
        desc.style.whiteSpace = WhiteSpace.Normal;
        desc.style.color = new Color(0.7f, 0.7f, 0.7f);
        desc.style.marginTop = 10;
        desc.style.marginBottom = 15;
        panel.Add(desc);

        _statsLabel = new Label("INITIALIZING BRAIN...");
        _statsLabel.style.color = new Color(0.18f, 0.82f, 0.9f);
        _statsLabel.style.fontSize = 14;
        panel.Add(_statsLabel);
        
        root.Add(panel);
    }

    private void CreateEnvironment()
    {
        if (_demoFloor == null)
        {
            _demoFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _demoFloor.transform.position = Vector3.zero;
            _demoFloor.transform.localScale = new Vector3(50, 1, 50);
            Renderer r = _demoFloor.GetComponent<Renderer>();
            if (r != null) r.material = floorMaterial ?? new Material(Shader.Find("Standard")) { color = new Color(0.15f, 0.2f, 0.15f) };
        }

        if (_foodTarget == null)
        {
            _foodTarget = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _foodTarget.name = "Food_Target";
            Renderer r = _foodTarget.GetComponent<Renderer>();
            if (r != null) 
            {
                Material m = new Material(Shader.Find("Shader Graphs/SH_UniversalToon"));
                m.SetColor("_Col1", new Color(1f,1f,0f));
                m.SetFloat("_USE_TEXTURE", 0f);
                r.material = m;
            }
        }
    }

    private void GenerateNeuralCreature()
    {
        AnimalDNA dna = new AnimalDNA();
        dna.Morphogenesis = new MorphogenesisDNA { GlobalGrowthRate = 1f, Regions = new List<BodyRegionDNA>() };
        
        dna.BodyPlan = new BodyPlanDNA { 
            Symmetry = SymmetryType.Bilateral, SpineSegments = 4, SpineSegmentLength = 0.8f, TailSegments = 3, TailSegmentLength = 0.8f, PosturePitch = 15f, SpineStiffness = 0.4f, 
            Limbs = new List<LimbDNA> { 
                new LimbDNA { Type = LimbType.Head, AttachedSegmentIndex = 0, JointCount = 2, BoneLengths = new float[] { 0.7f, 0.6f }, Pitch = -20, Yaw = 0, Roll = 0, AttachmentSpacing = 0f }, 
                new LimbDNA { Type = LimbType.Leg, AttachedSegmentIndex = 2, JointCount = 3, BoneLengths = new float[] { 1.2f, 1.2f, 0.4f }, Pitch = 90, Yaw = -20, Roll = 0, AttachmentSpacing = 1.2f }
            } 
        };
        dna.Morphogenesis.Regions.Add(new BodyRegionDNA { RegionType = BodyRegionType.Head, RelativeSize = 1.5f, GrowthRate = 1f });
        dna.Tissue = new TissueDNA { MuscleMass = 4f, FatMass = 0f, ArmorMass = 0f };
        dna.Skin = new SkinDNA { PatternName = "Scales", PrimaryColor = new Color(0.2f, 0.6f, 0.8f, 1f), SecondaryColor = new Color(0.1f, 0.2f, 0.4f, 1f) };
        dna.Organs = new List<OrganDNA> {
            new OrganDNA { Type = OrganType.Eye, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.5f, SurfaceAngleAround = 45, SurfaceDepth = 0.05f, MorphWidth = 1.5f, MorphLength = 1.5f, MorphSharpness = 2.0f },
            new OrganDNA { Type = OrganType.Eye, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.5f, SurfaceAngleAround = -45, SurfaceDepth = 0.05f, MorphWidth = 1.5f, MorphLength = 1.5f, MorphSharpness = 2.0f },
            new OrganDNA { Type = OrganType.Ear, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.2f, SurfaceAngleAround = 90, SurfaceDepth = 0.0f, MorphWidth = 1.2f, MorphLength = 2.0f, MorphSharpness = 2.0f },
            new OrganDNA { Type = OrganType.Ear, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.2f, SurfaceAngleAround = -90, SurfaceDepth = 0.0f, MorphWidth = 1.2f, MorphLength = 2.0f, MorphSharpness = 2.0f },
            new OrganDNA { Type = OrganType.Mouth, AttachedBoneName = "Head_J1", NormalizedAttachment = 0.9f, SurfaceAngleAround = 0, SurfaceDepth = 0.1f, MorphWidth = 1.0f, MorphLength = 1.5f, MorphSharpness = 3.0f }
        };

        dna.Brain = new BrainDNA {
            Nodes = new List<NodeDNA> {
                new NodeDNA { ID = 0, Type = NodeType.Sensor, SubType = (int)SensorType.Constant, BaseValue = 1f },
                new NodeDNA { ID = 1, Type = NodeType.Sensor, SubType = (int)SensorType.TargetAngle },
                new NodeDNA { ID = 2, Type = NodeType.Sensor, SubType = (int)SensorType.Vision },
                new NodeDNA { ID = 3, Type = NodeType.Actuator, SubType = (int)ActuatorType.Move },
                new NodeDNA { ID = 4, Type = NodeType.Actuator, SubType = (int)ActuatorType.Turn }
            },
            Synapses = new List<SynapseDNA> {
                new SynapseDNA { SourceNodeID = 0, TargetNodeID = 3, Weight = 0.4f },
                new SynapseDNA { SourceNodeID = 2, TargetNodeID = 3, Weight = 0.8f },
                new SynapseDNA { SourceNodeID = 1, TargetNodeID = 4, Weight = 1.2f } // slightly more aggressive turn weight
            }
        };

        transform.position = new Vector3(0, 2f, 0);
        transform.localRotation = Quaternion.identity;
        
        _locomotion.posturePitch = dna.BodyPlan.PosturePitch;
        _locomotion.spineStiffness = dna.BodyPlan.SpineStiffness;
        
        _simState = SkeletonGenerator.GenerateCreatureState(dna, transform.position);
        _simState.VisionRange = 50f;
        
        _visualizer.BuildSkeletonView(_simState.RootBone);
        _locomotion.InitializeLocomotion(_simState);
        _fleshBuilder.BuildFlesh(dna, transform);
        _organBuilder.BuildOrgans(dna, transform);
    }
}
