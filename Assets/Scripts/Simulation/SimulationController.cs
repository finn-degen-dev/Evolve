using UnityEngine;
using UnityEngine.UIElements;
using System.Collections;
using System.Linq;
using UnityEngine.InputSystem; // Added for the new Input System

/// <summary>
/// The Master Game Loop. 
/// Bootstraps the procedural world, renders it, and then starts the evolutionary ecosystem.
/// Includes hooks to provide live analytics to the UI framework dynamically.
/// </summary>
public class SimulationController : MonoBehaviour
{
    [Header("Core Systems")]
    public WorldGenerator worldGenerator;
    public HexGridVisualizer gridVisualizer;
    public EcosystemManager ecosystemManager;

    private UIDocument _uiDoc;
    
    // Main Menu Elements
    private VisualElement _mainMenu;
    private TextField _seedInput;
    private Button _btnGenerate;

    // HUD Elements
    private VisualElement _gameHud;
    private VisualElement _loadingScreen;
    private Label _lblTime;
    private Label _lblGen;
    private Label _lblPop;
    
    private VisualElement _minimapPanel;
    private VisualElement _minimap;
    private VisualElement _minimapBlip;
    private VisualElement _graph;
    
    private VisualElement _hoverPanel;
    private Label _hoverTitle;
    private Label _hoverData;
    
    private int _lastGen = -1;
    private uint _selectedId = 0;

    private void Start()
    {
        _uiDoc = FindObjectOfType<UIDocument>();
        BindUI();
    }
    
    private void BindUI()
    {
        if (_uiDoc == null || _uiDoc.rootVisualElement == null) return;
        var root = _uiDoc.rootVisualElement;
        
        // Bind Main Menu
        _mainMenu = root.Q<VisualElement>("main-menu-screen");
        _seedInput = root.Q<TextField>("seed-input");
        _btnGenerate = root.Q<Button>("btn-generate");

        if (_btnGenerate != null)
        {
            _btnGenerate.clicked += OnGenerateClicked;
        }

        // Bind Game HUD
        _gameHud = root.Q<VisualElement>("game-hud");
        _loadingScreen = root.Q<VisualElement>("loading-screen");
        _lblTime = root.Q<Label>("lbl-time");
        _lblGen = root.Q<Label>("lbl-gen");
        _lblPop = root.Q<Label>("lbl-pop");
        
        _minimapPanel = root.Q<VisualElement>("minimap-panel");
        _minimap = root.Q<VisualElement>("minimap-container");
        _graph = root.Q<VisualElement>("graph-container");
        
        _hoverPanel = root.Q<VisualElement>("hover-scanner-panel");
        _hoverTitle = root.Q<Label>("hover-title");
        _hoverData = root.Q<Label>("hover-data");

        if (_minimapPanel != null) _minimapPanel.style.display = DisplayStyle.None;
    }

    private void OnGenerateClicked()
    {
        // 1. Grab seed from UI
        if (_seedInput != null && int.TryParse(_seedInput.value, out int parsedSeed))
        {
            worldGenerator.currentSeed = parsedSeed;
        }

        // 2. Hide Main Menu & Show Loading Screen
        if (_mainMenu != null) _mainMenu.style.display = DisplayStyle.None;
        if (_loadingScreen != null) _loadingScreen.style.display = DisplayStyle.Flex;

        // 3. Start Generation Sequence
        StartCoroutine(StartGameSequence());
    }

    private IEnumerator StartGameSequence()
    {
        Debug.Log("[SimulationController] 1. Generating World Data...");
        yield return StartCoroutine(worldGenerator.GenerateWorldAsync());
        
        Debug.Log("[SimulationController] 2. Rendering World Visually...");
        yield return StartCoroutine(gridVisualizer.RenderGridAsync(worldGenerator.gridData));
        
        Debug.Log("[SimulationController] 3. Seeding Evolutionary Ecosystem...");
        ecosystemManager.InitializeEcosystem();
        
        // Hide loading screen, show gameplay HUD
        if (_loadingScreen != null) _loadingScreen.style.display = DisplayStyle.None;
        if (_gameHud != null) _gameHud.style.display = DisplayStyle.Flex;
        
        BuildMinimap();
    }

    private void Update()
    {
        if (ecosystemManager == null || _gameHud == null || _gameHud.style.display == DisplayStyle.None) return;
        
        UpdateTopHUD();
        UpdateScanner();
    }
    
    private void UpdateTopHUD()
    {
        if (_lblGen != null) _lblGen.text = $"GENERATION: {ecosystemManager.GenerationCount}";
        if (_lblTime != null) _lblTime.text = $"TIME: {ecosystemManager.GenerationTimer:F1}s";
        
        int alive = ecosystemManager.Population.Count(p => !p.State.IsDead);
        if (_lblPop != null) _lblPop.text = $"POPULATION: {alive} / {ecosystemManager.PopulationSize}";
        
        if (ecosystemManager.GenerationCount != _lastGen)
        {
            _lastGen = ecosystemManager.GenerationCount;
            UpdateGraph();
        }
    }
    
    private void UpdateScanner()
    {
        // Failsafes to prevent errors if the panel, camera, or mouse are unavailable
        if (_hoverPanel == null || Camera.main == null || Mouse.current == null) return;
        
        bool clicked = Mouse.current.leftButton.wasPressedThisFrame;
        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray ray = Camera.main.ScreenPointToRay(mousePos);
        
        uint hoverId = 0;

        if (Physics.Raycast(ray, out RaycastHit hit, 1000f))
        {
            IDMapObject idObj = hit.collider.GetComponentInParent<IDMapObject>();
            if (idObj != null)
            {
                hoverId = idObj.groupId;
                if (clicked) _selectedId = idObj.groupId;
            }
            else if (clicked)
            {
                _selectedId = 0; // Deselect if clicking on empty terrain
            }
        }
        else if (clicked)
        {
            _selectedId = 0;
        }

        uint activeId = hoverId != 0 ? hoverId : _selectedId;
        
        if (activeId != 0)
        {
            _hoverPanel.style.display = DisplayStyle.Flex;
            if (_minimapPanel != null) _minimapPanel.style.display = DisplayStyle.Flex;
            
            var creature = ecosystemManager.Population.FirstOrDefault(p => p.CreatureId == activeId);
            if (creature != null)
            {
                _hoverTitle.text = $"Species: {creature.State.DNA.Lineage} (Gen {creature.State.DNA.Generation})";
                _hoverData.text = $"Energy: {creature.State.Energy:F1} | Health: {creature.State.Health:F1}\n" +
                                  $"Fitness: {creature.State.Fitness:F1} | Age: {creature.State.Age:F1}\n" +
                                  $"Speed: {creature.State.WalkSpeed:F2} | Mass: {creature.State.Mass:F1}\n" +
                                  $"Brain Nodes: {creature.State.DNA.Brain.Nodes?.Count ?? 0}\n" +
                                  $"Diet: {(creature.State.BiteDamage > 5 ? "Carnivore" : "Herbivore")}";
                UpdateMinimapBlip(creature.State.Position, Color.red);
                return;
            }
            
            var plant = ecosystemManager.Flora.FirstOrDefault(p => p.PlantId == activeId);
            if (plant != null)
            {
                _hoverTitle.text = "Flora Entity";
                _hoverData.text = $"Age: {plant.State.Age:F1}\nGrowth Scale: {plant.State.GrowthScale:F2}\n" +
                                  $"Max Depth: {plant.State.DNA.MaxDepth}\nInternode Length: {plant.State.DNA.InternodeLength:F2}";
                UpdateMinimapBlip(plant.State.Position, Color.green);
                return;
            }
            
            // If the specifically selected entity died or was destroyed
            if (hoverId == 0) _selectedId = 0; 
        }
        
        _hoverPanel.style.display = DisplayStyle.None;
        if (_minimapPanel != null) _minimapPanel.style.display = DisplayStyle.None;
        if (_minimapBlip != null) _minimapBlip.style.display = DisplayStyle.None;
    }
    
    private void UpdateMinimapBlip(Vector3 worldPos, Color color)
    {
        if (_minimapBlip == null) return;
        _minimapBlip.style.display = DisplayStyle.Flex;
        _minimapBlip.style.backgroundColor = color;
        
        // Calculate dynamic bounds identically to the minimap builder
        float maxRadius = worldGenerator.mapRadius * worldGenerator.hexOuterRadius * 1.75f;
        float u = (worldPos.x / (maxRadius * 2f)) + 0.5f;
        float v = (worldPos.z / (maxRadius * 2f)) + 0.5f;
        
        // Minimap is 200x200 pixels
        float px = u * 200f;
        float py = (1f - v) * 200f; // UI Toolkit Y is downwards
        
        _minimapBlip.style.left = px - 4;
        _minimapBlip.style.top = py - 4;
    }
    
    private void UpdateGraph()
    {
        if (_graph == null || ecosystemManager.FitnessHistory.Count == 0) return;
        
        _graph.Clear();
        float maxFit = 1f;
        foreach (var f in ecosystemManager.FitnessHistory) if (f > maxFit) maxFit = f;
        
        foreach (var f in ecosystemManager.FitnessHistory)
        {
            var bar = new VisualElement();
            bar.style.width = 12;
            float pct = f / maxFit;
            bar.style.height = Length.Percent(pct * 100f);
            bar.style.backgroundColor = new Color(0f, 1f, 0.8f);
            bar.style.marginRight = 4;
            bar.style.alignSelf = Align.FlexEnd;
            _graph.Add(bar);
        }
    }

    private void BuildMinimap()
    {
        if (_minimap == null || worldGenerator.gridData == null) return;
        
        int size = 256; 
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        
        Color[] cols = new Color[size * size];
        for (int i = 0; i < cols.Length; i++) cols[i] = new Color(0, 0, 0, 0); // Transparent Background
        
        // Calculate bounds dynamically so the minimap encompasses the true physical footprint
        float maxRadius = worldGenerator.mapRadius * worldGenerator.hexOuterRadius * 1.75f;

        foreach (var cell in worldGenerator.gridData.cells.Values)
        {
            Vector3 worldPos = cell.coordinates.ToWorldPosition(worldGenerator.hexOuterRadius);
            
            // Map true world bounds into a perfectly square 0-1 percentage
            float u = (worldPos.x / (maxRadius * 2f)) + 0.5f;
            float v = (worldPos.z / (maxRadius * 2f)) + 0.5f;
            
            int px = Mathf.Clamp(Mathf.RoundToInt(u * size), 0, size - 1);
            int py = Mathf.Clamp(Mathf.RoundToInt(v * size), 0, size - 1);
            
            // Draw a small 3x3 footprint for each hex so the minimap is completely solid
            Color c = GetBiomeColor(cell.biome);
            for (int i = -1; i <= 1; i++) 
            {
                for (int j = -1; j <= 1; j++) 
                {
                    int nx = px + i; 
                    int ny = py + j;
                    if (nx >= 0 && nx < size && ny >= 0 && ny < size) 
                    {
                        // Skip exact corners to make the dots slightly rounded
                        if (Mathf.Abs(i) == 1 && Mathf.Abs(j) == 1) continue; 
                        cols[ny * size + nx] = c;
                    }
                }
            }
        }
        
        tex.SetPixels(cols);
        tex.Apply();
        
        _minimap.style.backgroundImage = new StyleBackground(tex);
        
        // Setup Tracking Blip
        if (_minimapBlip == null)
        {
            _minimapBlip = new VisualElement();
            _minimapBlip.style.position = Position.Absolute;
            _minimapBlip.style.width = 8;
            _minimapBlip.style.height = 8;
            _minimapBlip.style.backgroundColor = Color.red;
            _minimapBlip.style.display = DisplayStyle.None;
            _minimap.Add(_minimapBlip);
        }
    }
    
    private Color GetBiomeColor(BiomeType biome)
    {
        switch (biome)
        {
            case BiomeType.Ocean: return new Color(0.1f, 0.4f, 0.8f);
            case BiomeType.Coast: return new Color(0.8f, 0.8f, 0.6f);
            case BiomeType.Desert: return new Color(0.9f, 0.8f, 0.5f);
            case BiomeType.Savanna: return new Color(0.7f, 0.7f, 0.4f);
            case BiomeType.TropicalRainforest: return new Color(0.1f, 0.5f, 0.2f);
            case BiomeType.Grassland: return new Color(0.4f, 0.7f, 0.3f);
            case BiomeType.Forest: return new Color(0.2f, 0.5f, 0.2f);
            case BiomeType.Taiga: return new Color(0.3f, 0.5f, 0.4f);
            case BiomeType.Tundra: return new Color(0.7f, 0.8f, 0.8f);
            case BiomeType.IceCap: return new Color(0.9f, 0.95f, 1f);
            case BiomeType.Mountain: return new Color(0.6f, 0.6f, 0.6f);
            default: return Color.black;
        }
    }
}
