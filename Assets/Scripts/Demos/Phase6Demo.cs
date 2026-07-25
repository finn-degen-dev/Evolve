using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

[RequireComponent(typeof(UIDocument))]
public class Phase6Demo : MonoBehaviour
{
    public enum PlantType { OakTree, PineTree, Bush, AlienFlora }
    
    [Header("Demo Settings")]
    public PlantType currentPlant = PlantType.OakTree;
    public StyleSheet customStyleSheet;
    public Material floorMaterial;

    private UIDocument _uiDocument;
    private Camera _demoCamera;
    
    private GameObject _demoFloor;
    private List<SimPlantState> _ecosystem = new List<SimPlantState>();
    private List<PlantVisualizer> _visualizers = new List<PlantVisualizer>();
    private Dictionary<string, FloraProfile> _availableFlora = new Dictionary<string, FloraProfile>();

    private float _cameraDistance = 40f;
    private float _cameraYaw = 45f;
    private float _cameraPitch = 25f;
    private Vector2 _lastMousePos;

    async void Start()
    {
        _uiDocument = GetComponent<UIDocument>();
        _demoCamera = GetComponentInChildren<Camera>();
        
        if (_demoCamera == null)
        {
            GameObject camObj = new GameObject("DemoCamera");
            camObj.transform.SetParent(this.transform.parent);
            _demoCamera = camObj.AddComponent<Camera>();
            _demoCamera.backgroundColor = new Color(0.4f, 0.6f, 0.8f);
            _demoCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        // Switched from loading CreatureSkins to FloraProfiles
        var handle = Addressables.LoadAssetsAsync<FloraProfile>("FloraProfiles", profile => {
            if (profile != null) _availableFlora[profile.name] = profile;
        });
        
        await handle.Task;

        BuildUI();
        CreateFloor();
        SpawnEcosystem();
    }

    void Update()
    {
        // Advance the Headless Growth Simulation Ecosystem layer
        for (int i = 0; i < _ecosystem.Count; i++)
        {
            float oldScale = _ecosystem[i].GrowthScale;
            _ecosystem[i].UpdateSimulation(Time.deltaTime * 0.5f); // Fast forward time
            
            // Rebuild visual meshes when plants grow significantly (optimization)
            if (_ecosystem[i].GrowthScale - oldScale > 0.02f)
            {
                if (_visualizers[i] != null)
                {
                    // Generate stable Unique Plant ID per index mapping
                    uint plantId = (uint)(_ecosystem[i].Position.GetHashCode() ^ i);
                    _visualizers[i].BuildPlant(_ecosystem[i].DNA, _ecosystem[i].GrowthScale, plantId);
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
                if (Mathf.Abs(scroll) > 0.01f) _cameraDistance = Mathf.Clamp(_cameraDistance - Mathf.Sign(scroll) * 4f, 5f, 100f);
                Vector2 currentMousePos = mouse.position.ReadValue();
                if (mouse.rightButton.wasPressedThisFrame) _lastMousePos = currentMousePos;
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = currentMousePos - _lastMousePos;
                    _cameraYaw += delta.x * 0.3f;
                    _cameraPitch = Mathf.Clamp(_cameraPitch - delta.y * 0.3f, 5f, 85f);
                }
                _lastMousePos = currentMousePos;
            }
            
            Quaternion rotation = Quaternion.Euler(_cameraPitch, _cameraYaw, 0);
            Vector3 targetCamPos = Vector3.up * 10f + rotation * new Vector3(0, 0, -_cameraDistance);
            
            _demoCamera.transform.position = Vector3.Lerp(_demoCamera.transform.position, targetCamPos, Time.deltaTime * 5f);
            _demoCamera.transform.LookAt(Vector3.up * 10f);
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
        
        Label title = new Label("PHASE 6: PLANTS & ECOSYSTEM");
        title.AddToClassList("panel-header");
        title.style.fontSize = 20;
        title.style.color = Color.white;
        panel.Add(title);

        Label desc = new Label("Ecosystem simulates the headless growth of flora driven by procedural PlantDNA logic including Tropism, Branching, Textures, and Aging.");
        desc.style.whiteSpace = WhiteSpace.Normal;
        desc.style.color = new Color(0.7f, 0.7f, 0.7f);
        desc.style.marginTop = 10;
        desc.style.marginBottom = 15;
        panel.Add(desc);

        panel.Add(CreateButton("OAK TREE", PlantType.OakTree));
        panel.Add(CreateButton("PINE TREE", PlantType.PineTree));
        panel.Add(CreateButton("BUSH", PlantType.Bush));
        panel.Add(CreateButton("ALIEN FLORA", PlantType.AlienFlora));

        root.Add(panel);
    }

    private Button CreateButton(string text, PlantType type) 
    { 
        Button btn = new Button(() => { currentPlant = type; SpawnEcosystem(); }); 
        btn.text = text; 
        btn.AddToClassList("action-btn");
        btn.style.marginTop = 10;
        return btn; 
    }

    private void CreateFloor()
    {
        if (_demoFloor != null) return;
        _demoFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        _demoFloor.name = "EVOLVE_Ecosystem_Floor";
        _demoFloor.transform.SetParent(null);
        _demoFloor.transform.position = new Vector3(0, 0, 0);
        _demoFloor.transform.localScale = new Vector3(100, 1, 100);

        Renderer r = _demoFloor.GetComponent<Renderer>();
        if (r != null)
        {
            if (floorMaterial != null) r.material = floorMaterial;
            else
            {
                Shader shader = Shader.Find("Shader Graphs/SH_UniversalToon");
                if (shader == null) shader = Shader.Find("Standard");
                Material floorMat = new Material(shader);
                if (floorMat.HasProperty("_Col1")) floorMat.SetColor("_Col1", new Color(0.15f, 0.2f, 0.15f));
                else floorMat.color = new Color(0.15f, 0.2f, 0.15f);
                r.material = floorMat;
            }
        }
    }

    private void SpawnEcosystem()
    {
        // Cleanup existing flora
        foreach(var v in _visualizers) if (v != null) Destroy(v.gameObject);
        _visualizers.Clear();
        _ecosystem.Clear();

        PlantDNA dna = GetPlantDNA(currentPlant);

        // Spawn a varied cluster of flora dynamically
        for(int i = 0; i < 20; i++)
        {
            Vector3 pos = new Vector3(Random.Range(-50f, 50f), 0, Random.Range(-50f, 50f));
            
            SimPlantState state = new SimPlantState { 
                DNA = dna, 
                Position = pos, 
                // Spawning them 8-15 years old so they appear massive right from the start rather than saplings
                Age = Random.Range(8f, 15f), 
                MaxAge = 15f 
            };
            _ecosystem.Add(state);

            GameObject plantObj = new GameObject($"ProceduralPlant_{i}");
            plantObj.transform.position = pos;
            
            // Randomize rotation on Y for organic orientation variety
            plantObj.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            
            PlantVisualizer vis = plantObj.AddComponent<PlantVisualizer>();
            
            // Populate the vis with the dynamic Addressables
            foreach(var kvp in _availableFlora) vis.availableFlora.Add(kvp.Key, kvp.Value);
            
            _visualizers.Add(vis);
        }
    }

    private PlantDNA GetPlantDNA(PlantType type)
    {
        switch(type)
        {
            case PlantType.OakTree:
                return new PlantDNA { MaxDepth = 4, BranchesPerNode = 3, BranchAnglePitch = 45f, BranchAngleYaw = 120f, InternodeLength = 4.0f, LeafSize = 1.5f, Phototropism = 0.3f, Gravitropism = 0f, LeafColor = new Color(0.2f, 0.6f, 0.1f), BarkPattern = "RoughBark", LeafPattern = "Broadleaf" };
            case PlantType.PineTree:
                return new PlantDNA { MaxDepth = 5, BranchesPerNode = 4, BranchAnglePitch = 70f, BranchAngleYaw = 90f, InternodeLength = 3.0f, LeafSize = 1.0f, Phototropism = 0.5f, Gravitropism = 0.1f, LeafColor = new Color(0.1f, 0.4f, 0.2f), BarkPattern = "StripedBark", LeafPattern = "PineNeedles" };
            case PlantType.Bush:
                return new PlantDNA { MaxDepth = 3, BranchesPerNode = 4, BranchAnglePitch = 60f, BranchAngleYaw = 90f, InternodeLength = 1.2f, LeafSize = 0.6f, Phototropism = 0.1f, Gravitropism = -0.1f, LeafColor = new Color(0.4f, 0.8f, 0.2f), LeafPattern = "StripedLeaf" };
            case PlantType.AlienFlora:
                return new PlantDNA { MaxDepth = 4, BranchesPerNode = 2, BranchAnglePitch = 30f, BranchAngleYaw = 180f, InternodeLength = 4.5f, LeafSize = 2.0f, Phototropism = -0.2f, Gravitropism = 0.3f, LeafColor = new Color(0.8f, 0.1f, 0.6f), BarkPattern = "AlienBark", LeafPattern = "AlienLeaf" };
        }
        return new PlantDNA();
    }
}
