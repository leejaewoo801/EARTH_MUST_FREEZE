using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(BuildingSelectionOutline))]
public sealed class BuildingDetailsUI : MonoBehaviour
{
    [SerializeField] private BuildingPlacementManager placementManager;
    [SerializeField] private GridMouseSelector mouseSelector;
    [SerializeField] private Material outlineMaterial;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private UnityEvent selectionChanged = new();
    [Header("Embedded panels")]
    [SerializeField] private AssemblyDetailsUI assemblyPanel;
    [SerializeField] private ContainerDetailsUI containerPanel;
    [SerializeField] private UnityEngine.UI.Button[] focusButtons;

    [Header("Facility prefabs")]
    [SerializeField] private FacilityDetailsUI facilityPrefab;
    [SerializeField] private FacilityDetailsUI minerPrefab;
    [SerializeField] private FacilityDetailsUI conveyorPrefab;
    [SerializeField] private FacilityDetailsUI mergerPrefab;
    [SerializeField] private FacilityDetailsUI splitterPrefab;
    [SerializeField] private FacilityDetailsUI processorPrefab;
    [SerializeField] private FacilityDetailsUI separatorPrefab;
    [SerializeField] private FacilityDetailsUI manufacturingPlatformPrefab;
    [SerializeField] private FacilityDetailsUI storagePrefab;
    [SerializeField] private FacilityDetailsUI researchPrefab;
    [SerializeField] private FacilityDetailsUI stabilizerPrefab;
    [SerializeField] private FacilityDetailsUI cargoInputPrefab;
    [SerializeField] private FacilityDetailsUI cargoOutputPrefab;
    [SerializeField] private FacilityDetailsUI cargoElevatorPrefab;
    [SerializeField] private FacilityDetailsUI cargoPipePrefab;
    [SerializeField] private FacilityDetailsUI centralTechnologyPrefab;

    private readonly System.Collections.Generic.Dictionary<FacilityDetailsUI, FacilityDetailsUI> panels = new();
    private FacilityDetailsUI activePanel;
    private Vector2 initialPanelPosition;
    private float refreshTimer;
    private BuildingSelectionOutline outline;
    private FactoryCameraController cameraController;
    private BuildingCatalog catalog;
    private BuildingSelectionUI selection;
    private BuildingInstance detailTarget;
    public BuildingInstance SelectedBuilding => detailTarget != null ? detailTarget :
        selection?.Selected.Count == 1 ? selection.Selected[0] : null;
    public bool HasSelection => IsOpen || (selection != null && selection.HasSelection);
    private bool ShowingAssembly => assemblyPanel != null && assemblyPanel.gameObject.activeSelf;
    private bool ShowingContainer => containerPanel != null && containerPanel.gameObject.activeSelf;
    public bool IsOpen => ShowingAssembly || ShowingContainer || activePanel != null;
    public AssemblyItemIcon[] StorageSlots => containerPanel.Slots;

    private void Awake()
    {
        outline = GetComponent<BuildingSelectionOutline>();
        // 같은 프리팹을 쓰는 다른 정의도 건물 목록에서 지정한 이름으로 구분한다.
        var catalogUI = FindAnyObjectByType<BuildingCatalogUI>();
        if (catalogUI != null) catalog = catalogUI.Catalog;
        // Scene references cannot be stored in a prefab. Explicit scene overrides take priority.
        if (placementManager == null) placementManager = FindAnyObjectByType<BuildingPlacementManager>();
        if (mouseSelector == null) mouseSelector = FindAnyObjectByType<GridMouseSelector>();
        cameraController = FindAnyObjectByType<FactoryCameraController>();
        selection = new BuildingSelectionUI(this, placementManager, mouseSelector, outline, outlineMaterial, font);
        if (placementManager != null) placementManager.DemolitionStarted += TransferSelectionToDemolition;
        initialPanelPosition = facilityPrefab.Position;
        foreach (var button in focusButtons) button.onClick.AddListener(FocusSelectedBuilding);
        containerPanel.gameObject.SetActive(false);
        if (assemblyPanel != null) assemblyPanel.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (placementManager != null && placementManager.UIBlocksInput) return;
        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (escape && activePanel != null && activePanel.TryClosePicker()) return;
        if ((placementManager != null && (placementManager.BlocksBuildingSelection || placementManager.CompletedPipeThisFrame ||
            placementManager.CompletedMoveThisFrame)) || escape)
        {
            if (HasSelection) ClearSelection();
            return;
        }
        selection.HandleInput(cameraController == null || cameraController.WasShortRightClickThisFrame);
        if (!IsOpen) return;
        if (SelectedBuilding == null || !SelectedBuilding.isActiveAndEnabled || !SelectedBuilding.IsInitialized)
        {
            ClearSelection();
            return;
        }
        if (ShowingContainer && containerPanel.HasMultiplePages && Keyboard.current != null)
        {
            if (Keyboard.current.pageDownKey.wasPressedThisFrame) containerPanel.ChangePage(1);
            if (Keyboard.current.pageUpKey.wasPressedThisFrame) containerPanel.ChangePage(-1);
        }
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f) { RefreshView(); refreshTimer = 0.1f; }
    }

    internal string DisplayName(BuildingInstance building) =>
        catalog != null ? catalog.DisplayName(building.Definition) : building.Definition.BuildingName;

    public void SelectBuilding(BuildingInstance building)
    {
        if (building == null || !building.IsInitialized) { ClearSelection(); return; }
        if (IsOpen && detailTarget == building) return;
        selection.Clear();
        var position = ShowingAssembly ? assemblyPanel.Position : ShowingContainer ? containerPanel.Position :
            activePanel != null ? activePanel.Position : initialPanelPosition;
        detailTarget = building;
        HideFacility();
        building.TryGetComponent(out RecipeProcessor processor);
        building.TryGetComponent(out ItemContainer storage);
        bool assembly = assemblyPanel != null && AssemblyDetailsUI.Supports(processor);
        containerPanel.gameObject.SetActive(storage != null);
        if (assemblyPanel != null) assemblyPanel.gameObject.SetActive(assembly);
        outline.Show(building, outlineMaterial);
        string displayName = DisplayName(building);
        if (assembly) assemblyPanel.Bind(processor, displayName, position, outline);
        else if (storage != null) containerPanel.Bind(storage, displayName, position);
        else
        {
            var prefab = ResolvePrefab(building.Definition);
            if (!panels.TryGetValue(prefab, out activePanel))
            {
                activePanel = Instantiate(prefab, transform, false);
                panels.Add(prefab, activePanel);
            }
            activePanel.gameObject.SetActive(true);
            activePanel.Bind(building, displayName, position, catalog?.Preview(building.Definition));
        }
        selectionChanged.Invoke();
    }

    private FacilityDetailsUI ResolvePrefab(BuildingDefinition definition) => definition switch
    {
        ProductionBuildingDefinition => minerPrefab,
        ProcessingBuildingDefinition { UsesOutputPorts: false } => manufacturingPlatformPrefab,
        ProcessingBuildingDefinition { RecipePerOutput: true } => separatorPrefab,
        ProcessingBuildingDefinition => processorPrefab,
        ResearchBuildingDefinition { IsMilestoneFacility: true } => centralTechnologyPrefab,
        ResearchBuildingDefinition => researchPrefab,
        InfrastructureBuildingDefinition { IsStabilizer: true } => stabilizerPrefab,
        LogisticsBuildingDefinition logistics => logistics.Type switch
        {
            LogisticsType.Conveyor => conveyorPrefab,
            LogisticsType.Merger => mergerPrefab,
            LogisticsType.Splitter => splitterPrefab,
            LogisticsType.Storage => storagePrefab,
            LogisticsType.CargoInput => cargoInputPrefab,
            LogisticsType.CargoOutput => cargoOutputPrefab,
            LogisticsType.CargoElevator => cargoElevatorPrefab,
            LogisticsType.CargoPipe => cargoPipePrefab,
            _ => facilityPrefab
        },
        _ => facilityPrefab
    };

    private void HideFacility()
    {
        if (activePanel == null) return;
        activePanel.gameObject.SetActive(false);
        activePanel = null;
    }

    public void RefreshView()
    {
        if (detailTarget == null) return;
        if (ShowingAssembly) assemblyPanel.Refresh();
        else if (ShowingContainer) containerPanel.Refresh();
        else if (activePanel != null) activePanel.Refresh();
    }

    internal void FocusSelectedBuilding()
    {
        if (cameraController == null || SelectedBuilding == null || !SelectedBuilding.isActiveAndEnabled) return;
        cameraController.FocusOn(SelectedBuilding.transform.position);
    }

    private void TransferSelectionToDemolition()
    {
        if (!HasSelection) return;
        if (detailTarget != null) placementManager.StageDemolition(detailTarget);
        else foreach (var building in selection.Selected) placementManager.StageDemolition(building);
        ClearSelection();
    }

    public void ClearSelection()
    {
        selection?.Clear();
        detailTarget = null;
        HideFacility();
        if (assemblyPanel != null) assemblyPanel.gameObject.SetActive(false);
        if (containerPanel != null) containerPanel.gameObject.SetActive(false);
        if (outline != null) outline.Clear();
    }
    private void OnDisable() => ClearSelection();
    private void OnDestroy()
    {
        if (placementManager != null) placementManager.DemolitionStarted -= TransferSelectionToDemolition;
        foreach (var button in focusButtons)
            if (button != null) button.onClick.RemoveListener(FocusSelectedBuilding);
    }
}
