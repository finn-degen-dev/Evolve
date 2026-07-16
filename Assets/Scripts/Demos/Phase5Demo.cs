using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using System.Linq;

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
    private VisualElement _brainPanel;
    private VisualElement _synapseContainer;
    private Dictionary<int, Label> _nodeLabels = new Dictionary<int, Label>();
    private Dictionary<int, VisualElement> _nodeBoxes = new Dictionary<int, VisualElement>();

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
        BuildBrainUI();
        CreateEnvironment();
        GenerateNeuralCreature();
    }

    private void Update()
    {
        // Dynamic, erratic prey movement & Predator Interaction Logic
        if (_foodTarget != null)
        {
            float t = Time.time;
            Vector3 randomForce = new Vector3(Mathf.PerlinNoise(t * 0.8f, 0) - 0.5f, 0, Mathf.PerlinNoise(0, t * 0.8f) - 0.5f) * 15f;
            _foodVelocity += randomForce * Time.deltaTime;
            
            // Elastic pull towards center to keep it in the arena
            Vector3 centerPull = (Vector3.zero - _foodTarget.transform.position) * 0.5f;
            _foodVelocity += centerPull * Time.deltaTime;
            
            // Flee / Being Eaten from predator 
            Vector3 fleeVector = _foodTarget.transform.position - transform.position;
            if (fleeVector.sqrMagnitude < 6f) 
            {
                // Harvest biomass logic (Eat target, reset, give energy)
                _foodTarget.transform.position = new Vector3(Random.Range(-20f, 20f), 0.5f, Random.Range(-20f, 20f));
                _foodVelocity = Vector3.zero;
                if (_simState != null) _simState.Energy = Mathf.Min(100f, _simState.Energy + 60f); // Restores creature!
            }
            else if (fleeVector.sqrMagnitude < 35f)
            {
                _foodVelocity += fleeVector.normalized * (10f * Time.deltaTime);
            }

            _foodVelocity = Vector3.ClampMagnitude(_foodVelocity, 8f);
            _foodTarget.transform.position += _foodVelocity * Time.deltaTime;
            _foodTarget.transform.position = new Vector3(_foodTarget.transform.position.x, 0.5f, _foodTarget.transform.position.z);
            
            _simEnv.TargetPosition = _foodTarget.transform.position;
            _locomotion.lookTarget = _simEnv.TargetPosition; 
        }

        if (_simState != null)
        {
            _simState.UpdateSimulation(Time.deltaTime, _simEnv);
            
            if (_statsLabel != null)
            {
                string textOutput = $"[PHYSICS]\n" +
                               $"CURRENT SPEED: {_simState.CurrentSpeed:F2} m/s\n" +
                               $"VISION RANGE: {_simState.VisionRange:F1} m\n" +
                               $"ENERGY: {_simState.Energy:F1} %\n\n" +
                               $"[HORMONES]\n" +
                               $"ADRENALINE: {_simState.Hormones[(int)HormoneType.Adrenaline]:F2}\n" +
                               $"FEAR: {_simState.Hormones[(int)HormoneType.Fear]:F2}";
                               
                _statsLabel.text = textOutput;
            }

            if (_simState.BrainNodes != null)
            {
                for (int i = 0; i < _simState.BrainNodes.Length; i++)
                {
                    if (_nodeLabels.ContainsKey(i))
                    {
                        float val = _simState.BrainNodes[i];
                        _nodeLabels[i].text = val.ToString("F2");
                        
                        // Live visual flashing updates
                        float alpha = Mathf.Clamp01(Mathf.Abs(val));
                        _nodeBoxes[i].style.backgroundColor = new Color(0.08f + alpha * 0.2f, 0.1f + alpha * 0.2f, 0.12f + alpha * 0.2f, 0.95f);
                    }
                }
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
        
        Label desc = new Label("Creature evaluates a full neural network continuously. Hormones drive physical capabilities. Starving causes Panic/Fear.");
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

    private void BuildBrainUI()
    {
        _brainPanel = new VisualElement();
        _brainPanel.AddToClassList("brain-panel");
        
        var header = new VisualElement();
        header.AddToClassList("brain-header");
        
        var title = new Label("LIVE BRAIN ACTIVITY");
        title.AddToClassList("brain-title");
        
        Button toggleBtn = null;

        toggleBtn = new Button(() =>
        {
            _brainPanel.ToggleInClassList("collapsed");

            if (_brainPanel.ClassListContains("collapsed"))
                toggleBtn.text = "▲";
            else
                toggleBtn.text = "▼";
        });

        toggleBtn.text = "▼";
        toggleBtn.AddToClassList("brain-toggle-btn");
        
        header.Add(title);
        header.Add(toggleBtn);
        _brainPanel.Add(header);
        
        var graphArea = new VisualElement();
        graphArea.AddToClassList("brain-graph-area");
        _brainPanel.Add(graphArea);

        _synapseContainer = new VisualElement();
        _synapseContainer.style.position = Position.Absolute;
        _synapseContainer.style.left = 0;
        _synapseContainer.style.top = 0;
        _synapseContainer.style.right = 0;
        _synapseContainer.style.bottom = 0;
        graphArea.Add(_synapseContainer);

        var root = _uiDocument.rootVisualElement;
        root.Add(_brainPanel);
    }

    private void PopulateBrainGraph()
    {
        if (_simState == null || _simState.DNA.Brain.Nodes == null) return;
        
        _synapseContainer.Clear();
        var graphArea = _brainPanel.Q<VisualElement>(className: "brain-graph-area");
        
        var existingNodes = graphArea.Query<VisualElement>(className: "brain-node").ToList();
        foreach (var n in existingNodes) n.RemoveFromHierarchy();
        
        _nodeLabels.Clear();
        _nodeBoxes.Clear();

        // Draw Synapses via native UI Toolkit mathematical layout bridging!
        foreach (var syn in _simState.DNA.Brain.Synapses)
        {
            var sourceNode = _simState.DNA.Brain.Nodes[syn.SourceNodeID];
            var targetNode = _simState.DNA.Brain.Nodes[syn.TargetNodeID];
            
            // Connect center-right of source to center-left of target
            Vector2 startPos = sourceNode.UIDesignPos + new Vector2(130, 25); 
            Vector2 endPos = targetNode.UIDesignPos + new Vector2(0, 25); 
            
            float dist = Vector2.Distance(startPos, endPos);
            float angle = Mathf.Atan2(endPos.y - startPos.y, endPos.x - startPos.x) * Mathf.Rad2Deg;
            
            var line = new VisualElement();
            line.style.position = Position.Absolute;
            line.style.left = startPos.x;
            line.style.top = startPos.y;
            line.style.width = dist;
            line.style.height = 3;
            line.style.backgroundColor = syn.Weight > 0 ? new Color(0.2f, 0.8f, 0.2f, 0.8f) : new Color(0.8f, 0.2f, 0.2f, 0.8f);
            line.style.transformOrigin = new TransformOrigin(0, 0);
            line.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
            
            _synapseContainer.Add(line);
        }

        // Draw Nodes
        foreach (var node in _simState.DNA.Brain.Nodes)
        {
            var box = new VisualElement();
            box.AddToClassList("brain-node");
            box.style.left = node.UIDesignPos.x;
            box.style.top = node.UIDesignPos.y;

            Color typeColor = Color.white;
            string subTypeName = "";
            
            if (node.Type == NodeType.Sensor) { typeColor = new Color(0.2f, 0.6f, 1.0f); subTypeName = ((SensorType)node.SubType).ToString(); }
            else if (node.Type == NodeType.Math) { typeColor = new Color(0.7f, 0.2f, 1.0f); subTypeName = ((MathType)node.SubType).ToString(); }
            else if (node.Type == NodeType.Actuator) { typeColor = new Color(1.0f, 0.6f, 0.2f); subTypeName = ((ActuatorType)node.SubType).ToString(); }
            else if (node.Type == NodeType.Memory) { typeColor = new Color(0.2f, 0.8f, 0.4f); subTypeName = "Memory"; }
            else if (node.Type == NodeType.Hormone) { typeColor = new Color(1.0f, 0.2f, 0.6f); subTypeName = ((HormoneType)node.SubType).ToString(); }

            box.style.borderTopColor = typeColor;

            var nameLbl = new Label($"{node.Type}\n{subTypeName}");
            nameLbl.AddToClassList("brain-node-title");
            
            var valLbl = new Label("0.00");
            valLbl.AddToClassList("brain-node-value");
            valLbl.style.color = typeColor;
            
            box.Add(nameLbl);
            box.Add(valLbl);
            
            graphArea.Add(box);
            _nodeLabels[node.ID] = valLbl;
            _nodeBoxes[node.ID] = box;
        }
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

        // 4-Layer "Starter Brain" for Predator (Includes Hormones Fear & Adrenaline)
        dna.Brain = new BrainDNA {
            Nodes = new List<NodeDNA> {
                // Col 1: Sensors
                new NodeDNA { ID = 0, Type = NodeType.Sensor, SubType = (int)SensorType.TargetAngle, UIDesignPos = new Vector2(20, 20) },
                new NodeDNA { ID = 1, Type = NodeType.Sensor, SubType = (int)SensorType.Vision, UIDesignPos = new Vector2(20, 80) },
                new NodeDNA { ID = 2, Type = NodeType.Sensor, SubType = (int)SensorType.Energy, UIDesignPos = new Vector2(20, 140) },
                new NodeDNA { ID = 3, Type = NodeType.Sensor, SubType = (int)SensorType.Time, UIDesignPos = new Vector2(20, 200) },

                // Col 2: Math Pre-Processing (Chained)
                new NodeDNA { ID = 4, Type = NodeType.Math, SubType = (int)MathType.Multiply, UIDesignPos = new Vector2(200, 20) },
                new NodeDNA { ID = 5, Type = NodeType.Math, SubType = (int)MathType.Relu, UIDesignPos = new Vector2(200, 80) },
                new NodeDNA { ID = 6, Type = NodeType.Math, SubType = (int)MathType.Sine, UIDesignPos = new Vector2(200, 140) },
                
                // New: Invert energy node (when low energy, output goes HIGH)
                new NodeDNA { ID = 13, Type = NodeType.Math, SubType = (int)MathType.Invert, UIDesignPos = new Vector2(200, 200) },
                
                // Col 3: Logic & Memory Integration
                new NodeDNA { ID = 7, Type = NodeType.Memory, SubType = 0, UIDesignPos = new Vector2(380, 20) },
                new NodeDNA { ID = 8, Type = NodeType.Math, SubType = (int)MathType.Tanh, UIDesignPos = new Vector2(380, 80) },
                new NodeDNA { ID = 9, Type = NodeType.Math, SubType = (int)MathType.Add, UIDesignPos = new Vector2(380, 140) },

                // Hormone Nodes
                new NodeDNA { ID = 12, Type = NodeType.Hormone, SubType = (int)HormoneType.Adrenaline, UIDesignPos = new Vector2(380, 200) },
                new NodeDNA { ID = 14, Type = NodeType.Hormone, SubType = (int)HormoneType.Fear, UIDesignPos = new Vector2(380, 260) },

                // Col 4: Actuators
                new NodeDNA { ID = 10, Type = NodeType.Actuator, SubType = (int)ActuatorType.Turn, UIDesignPos = new Vector2(560, 50) },
                new NodeDNA { ID = 11, Type = NodeType.Actuator, SubType = (int)ActuatorType.Move, UIDesignPos = new Vector2(560, 110) }
            },
            Synapses = new List<SynapseDNA> {
                // Turning circuit (Angle -> Tanh -> Turn) - Bypassed Memory to prevent death-spiraling overshoots!
                new SynapseDNA { SourceNodeID = 0, TargetNodeID = 8, Weight = 1.5f },
                new SynapseDNA { SourceNodeID = 8, TargetNodeID = 10, Weight = 1.5f },

                // Movement circuit (Vision & Energy -> Relu & Multiply -> Add -> Move)
                new SynapseDNA { SourceNodeID = 1, TargetNodeID = 5, Weight = 1.0f },
                new SynapseDNA { SourceNodeID = 5, TargetNodeID = 4, Weight = 1.0f },
                new SynapseDNA { SourceNodeID = 2, TargetNodeID = 4, Weight = 1.0f },
                new SynapseDNA { SourceNodeID = 4, TargetNodeID = 9, Weight = 1.0f },
                new SynapseDNA { SourceNodeID = 9, TargetNodeID = 11, Weight = 1.0f },

                // Idle wander noise (Time -> Sine -> Add -> Turn & Move)
                new SynapseDNA { SourceNodeID = 3, TargetNodeID = 6, Weight = 2.0f },
                new SynapseDNA { SourceNodeID = 6, TargetNodeID = 9, Weight = 0.2f },
                new SynapseDNA { SourceNodeID = 6, TargetNodeID = 10, Weight = 0.3f },

                // Hormone Drive: Vision -> Adrenaline Spike! (Speeds creature up physically)
                new SynapseDNA { SourceNodeID = 1, TargetNodeID = 12, Weight = 1.5f },

                // Hormone Drive: Starving -> Fear Spike! (Makes creature turning erratic and panicky)
                new SynapseDNA { SourceNodeID = 2, TargetNodeID = 13, Weight = 1.0f }, // Feed Energy to Invert
                new SynapseDNA { SourceNodeID = 13, TargetNodeID = 14, Weight = 1.5f }  // Feed Invert to Fear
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
        
        PopulateBrainGraph();
    }
}
