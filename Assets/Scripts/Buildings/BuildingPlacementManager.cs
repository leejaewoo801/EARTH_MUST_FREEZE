using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class BuildingPlacementManager : MonoBehaviour
{
    public enum PlacementMode { None, Build, Demolish, PipeDirection, Move }
    private enum DemolitionDrag { None, Select, Deselect }
    [Serializable]
    public class HotbarSlot
    {
        public Key key;
        public BuildingDefinition building;
    }

    [Header("References")]
    [SerializeField] private GridSystem gridSystem;
    [SerializeField] private GridMouseSelector mouseSelector;
    [SerializeField] private GameObject runtimeGrid;
    [SerializeField] private FactoryCameraController cameraController;
    [Header("Fixed Facility")]
    [SerializeField] private BuildingInstance cargoElevator;
    [SerializeField] private LogisticsBuildingDefinition cargoElevatorDefinition;
    [SerializeField] private LogisticsBuildingDefinition cargoPipeDefinition;
    [SerializeField] private Shader cargoButtonShader;
    [Header("Hotbar")]
    [SerializeField] private HotbarSlot[] hotbar;
    [Header("Preview Materials")]
    [SerializeField] private Material validMaterial;
    [SerializeField] private Material invalidMaterial;
    [Header("Conveyor Placement")]
    [SerializeField, Min(0.1f)] private float doubleClickInterval = 0.3f;
    [SerializeField, Min(1f)] private float doubleClickDistance = 8f;

    private PlacementMode currentMode;
    private BuildingDefinition selectedBuilding;
    private int rotationSteps;
    private bool selectedConveyor;
    private int routeRotationSteps;
    private int effectiveRotationSteps;
    private GridDirection? snappedStartInput;
    private GridDirection? snappedEndOutput;
    private bool suppressEndSnap;
    private GridPosition suppressedEndCell;
    private GameObject previewRoot;
    private PlacementDirectionIndicators indicators;
    private readonly List<Preview> previews = new();
    private readonly ConveyorPath conveyorPath = new();
    private CargoPipeButtons pipeButtons;
    private CargoPipePath pipePath;
    private int completedPipeFrame = -1;
    public bool CompletedPipeThisFrame => completedPipeFrame == Time.frameCount;
    private int completedMoveFrame = -1;
    public bool CompletedMoveThisFrame => completedMoveFrame == Time.frameCount;
    private readonly List<BuildingInstance> moving = new();
    private readonly HashSet<GameObject> movingObjects = new();
    private BuildingInstance moveAnchor;
    private ResourceNode[] moveResources;
    private readonly List<GameObject> constructionBatch = new();
    private readonly Dictionary<BuildingInstance, DemolitionPreview> demolitionSelection = new();
    private DemolitionDrag demolitionDrag;
    private Vector2? lastDemolitionPoint;
    private bool previewDirty = true;
    private GridPosition lastPreviewCell;
    private int lastGridRevision = -1;
    private bool canCompleteConveyor;
    private bool hasPreviousClick;
    private float lastClickTime;
    private Vector2 lastClickPosition;
    private GridPosition lastClickCell;

    public HotbarSlot[] Hotbar => hotbar;
    internal WorldState World { get; set; }
    internal bool TravelBlocked { get; set; }
    internal LogisticsBuildingDefinition ElevatorDefinition => cargoElevatorDefinition;
    public WarehouseInventory Warehouse => World?.Warehouse ?? gridSystem.Warehouse;
    public MilestoneProgress Progress => World != null ? World.Progress : gridSystem != null ? gridSystem.Progress : null;
    public bool IsUnlocked(BuildingDefinition definition) => World != null
        ? Progress == null || Progress.IsUnlocked(definition) : gridSystem != null && gridSystem.IsUnlocked(definition);
    public const int HotbarSize = 10;
    private bool menuBlocksInput;
    public bool UIBlocksInput { get => TravelBlocked || menuBlocksInput; set => menuBlocksInput = value; }

    // 공통 단축키와 패널은 유지하고 씬에 속한 참조만 교체한다.
    internal void BindRegion(RegionScene view)
    {
        gridSystem = view != null ? view.grid : null;
        runtimeGrid = view != null ? view.runtimeGrid : null;
        cargoElevator = view != null ? view.elevator : null;
        mouseSelector.Bind(gridSystem);
        if (runtimeGrid != null) runtimeGrid.SetActive(false);
    }
    public event Action HotbarChanged;
    internal event Action DemolitionStarted;
    public event Action DemolitionChanged;
    private static readonly Key[] hotbarKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
    public static Key HotbarKey(int index) => hotbarKeys[index];
    public BuildingDefinition SelectedBuilding => selectedBuilding;
    public bool IsBuildMode => currentMode == PlacementMode.Build;
    public bool IsDemolitionMode => currentMode == PlacementMode.Demolish;
    public int DemolitionCount => demolitionSelection.Count;
    public bool IsPlacementMode => currentMode != PlacementMode.None;
    // 기존 파이프를 클릭했을 때만 방향 버튼과 일반 선택을 함께 표시한다.
    internal bool BlocksBuildingSelection => IsPlacementMode &&
        (currentMode != PlacementMode.PipeDirection || pipeButtons.Source == cargoElevator);
    public GridDirection ConveyorPreviewDirection => GridDirectionUtility.FromRotationSteps(effectiveRotationSteps);
    public bool IsConveyorSnapped { get; private set; }
    public bool IsConveyorEndSnapped => conveyorPath.FixedOutput.HasValue || snappedEndOutput.HasValue;
    public bool IsDrawingConveyor => selectedConveyor && conveyorPath.IsDrawing;
    public IReadOnlyList<GridPosition> ConveyorPreviewCells => conveyorPath.Cells;

    private sealed class Preview
    {
        public GameObject Object;
        public Renderer[] Renderers;
        public ConveyorGeometry Geometry;
        private Material material;

        public void SetMaterial(Material next)
        {
            if (next == null || next == material) return;
            material = next;
            foreach (Renderer renderer in Renderers)
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = next;
                renderer.sharedMaterials = slots;
            }
        }
    }

    private sealed class DemolitionPreview
    {
        private readonly List<(Renderer renderer, Material[] materials, ShadowCastingMode shadows)> originals = new();

        public DemolitionPreview(BuildingInstance building, Material hologram)
        {
            building.TryGetComponent(out Conveyor conveyor);
            foreach (var renderer in building.GetComponentsInChildren<Renderer>(true))
            {
                if (conveyor != null && conveyor.IsItemVisual(renderer.transform)) continue;
                Material[] materials = renderer.sharedMaterials;
                originals.Add((renderer, materials, renderer.shadowCastingMode));
                var replacement = new Material[materials.Length];
                Array.Fill(replacement, hologram);
                renderer.sharedMaterials = replacement;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public void Restore()
        {
            foreach (var (renderer, materials, shadows) in originals)
            {
                if (renderer == null) continue;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = shadows;
            }
        }
    }

    private void Awake()
    {
        if (cargoElevator != null) RegisterCargoElevator();
        Array.Resize(ref hotbar, HotbarSize);
        for (int i = 0; i < HotbarSize; i++)
        {
            if (hotbar[i] == null) hotbar[i] = new HotbarSlot();
            hotbar[i].key = HotbarKey(i);
        }
    }

    private void RegisterCargoElevator()
    {
        if (gridSystem == null || cargoElevatorDefinition == null || cargoElevatorDefinition.Type != LogisticsType.CargoElevator)
        {
            Debug.LogError("화물 엘리베이터의 그리드와 건물 정의를 확인하세요.", this);
            return;
        }

        Vector2Int size = cargoElevatorDefinition.Size;
        GridPosition origin = gridSystem.GetCenteredPlacementOrigin(cargoElevator.transform.position, size);
        if (!gridSystem.TryOccupy(origin, size, cargoElevator.gameObject))
        {
            Debug.LogError($"화물 엘리베이터 배치 실패: {origin}", cargoElevator);
            return;
        }
        cargoElevator.transform.position = gridSystem.GetBuildingCenterWorldPosition(origin, size);
        cargoElevator.Initialize(gridSystem, cargoElevatorDefinition, origin, size, 0, null);
    }

    public bool AssignHotbar(int index, BuildingDefinition definition)
    {
        if (index < 0 || index >= HotbarSize) return false;
        hotbar[index].building = definition;
        HotbarChanged?.Invoke();
        return true;
    }

    private void Start()
    {
        if (runtimeGrid != null) runtimeGrid.SetActive(IsPlacementMode);
    }

    private void Update()
    {
        if (UIBlocksInput)
        {
            demolitionDrag = DemolitionDrag.None;
            return;
        }
        HandleHotbarInput();
        Keyboard keyboard = Keyboard.current;
        if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
            (cameraController != null && cameraController.WasShortRightClickThisFrame))
        {
            ExitCurrentMode();
            return;
        }
        if (keyboard != null && keyboard.xKey.wasPressedThisFrame)
        {
            if (IsDemolitionMode) ExitCurrentMode();
            else EnterDemolitionMode();
            return;
        }
        if (currentMode == PlacementMode.Build)
        {
            if (pipePath != null)
            {
                UpdatePipePlacement();
                return;
            }
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                RotatePlacement();
            }
            UpdateBuildPlacement();
        }
        else if (currentMode == PlacementMode.Demolish)
            UpdateDemolition();
        else if (currentMode == PlacementMode.Move)
            UpdateMove();
        else if (cargoPipeDefinition != null && cargoButtonShader != null)
            UpdatePipeSelection();
    }

    private void HandleHotbarInput()
    {
        if (Keyboard.current == null || hotbar == null) return;
        foreach (HotbarSlot slot in hotbar)
        {
            if (slot != null && slot.building != null && Keyboard.current[slot.key].wasPressedThisFrame)
            {
                EnterBuildMode(slot.building);
                return;
            }
        }
    }

    private void RotatePlacement()
    {
        if (IsDrawingConveyor && !conveyorPath.FixedOutput.HasValue && snappedEndOutput.HasValue)
        {
            suppressEndSnap = true;
            suppressedEndCell = conveyorPath.Cells[conveyorPath.Cells.Count - 1];
            snappedEndOutput = null;
        }
        else if (IsDrawingConveyor) routeRotationSteps = (routeRotationSteps + 1) % 4;
        else rotationSteps = (rotationSteps + 1) % 4;
        previewDirty = true;
    }

    public void EnterBuildMode(BuildingDefinition definition)
    {
        if (TravelBlocked) return;
        ExitCurrentMode();
        if (definition == null || !definition.PlayerBuildable || definition.BuildingPrefab == null || !IsUnlocked(definition) || mouseSelector == null)
            return;
        if (!definition.BuildingPrefab.TryGetComponent<BuildingInstance>(out _))
        {
            Debug.LogError("Building prefab needs a BuildingInstance component.", definition);
            return;
        }
        if (!definition.TryValidatePorts(out string error))
        {
            Debug.LogWarning(error, definition);
            return;
        }
        if (definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoPipe })
        {
            // 목록과 퀵슬롯으로도 독립적인 파이프를 설치하지 않는다.
            if (cargoElevator != null && cargoPipeDefinition != null && cargoButtonShader != null)
                ShowPipeButtons(cargoElevator);
            return;
        }
        selectedBuilding = definition;
        selectedConveyor = definition.UsesConveyorPath;
        currentMode = PlacementMode.Build;
        if (runtimeGrid != null) runtimeGrid.SetActive(true);
        CreatePreviewRoot();
        // 긴 벨트는 양 끝만, 일반 건물은 실제 포트 수만큼 표시한다.
        CreateIndicators(selectedConveyor ? 2 : definition.InputPorts.Count + definition.OutputPorts.Count);
        previewDirty = true;
    }

    private void CreateIndicators(int count)
    {
        GameObject ports = new GameObject("Hologram Ports");
        ports.transform.SetParent(previewRoot.transform, false);
        indicators = ports.AddComponent<PlacementDirectionIndicators>();
        indicators.Initialize(validMaterial, count);
    }

    private void CreatePreviewRoot()
    {
        previewRoot = new GameObject("Building Holograms");
        previewRoot.transform.SetParent(transform, false);
        previewRoot.SetActive(false);
    }

    private void ShowPipeButtons(BuildingInstance source)
    {
        if (pipeButtons == null)
        {
            var root = new GameObject("Cargo Pipe Directions");
            root.transform.SetParent(transform, false);
            pipeButtons = root.AddComponent<CargoPipeButtons>();
            pipeButtons.Initialize(cargoButtonShader);
        }
        pipeButtons.Show(source);
        currentMode = PlacementMode.PipeDirection;
    }

    private void UpdatePipeSelection()
    {
        var mouse = Mouse.current;
        if (mouse == null || PointerOverUI()) return;
        bool pressed = mouse.leftButton.wasPressedThisFrame;
        if (Keyboard.current != null && Keyboard.current.ctrlKey.isPressed)
        {
            if (pressed && currentMode == PlacementMode.PipeDirection) ExitCurrentMode();
            return;
        }
        if (currentMode == PlacementMode.PipeDirection)
        {
            var source = pipeButtons.Source;
            if (source == null || !gridSystem.HasBuilding(source.gameObject)) { ExitCurrentMode(); return; }
            var camera = Camera.main;
            if (camera != null && pipeButtons.Hover(camera.ScreenPointToRay(mouse.position.ReadValue()), out var direction))
            {
                if (!pressed) return;
                pipePath = new CargoPipePath(source, direction);
                pipeButtons.gameObject.SetActive(false);
                currentMode = PlacementMode.Build;
                selectedBuilding = cargoPipeDefinition;
                if (runtimeGrid != null) runtimeGrid.SetActive(true);
                CreatePreviewRoot();
                return;
            }
        }
        if (!pressed) return;
        if (mouseSelector.TryGetMouseBuilding(out var building) && CargoPipePath.IsSource(building))
            ShowPipeButtons(building);
        else if (currentMode == PlacementMode.PipeDirection)
            ExitCurrentMode();
    }

    private void UpdatePipePlacement()
    {
        if (PointerOverUI() || !mouseSelector.TryGetMouseGridPosition(out var cursor))
        {
            previewRoot.SetActive(false);
            hasPreviousClick = false;
            return;
        }
        if (previewDirty || cursor != lastPreviewCell || lastGridRevision != gridSystem.OccupancyVersion)
        {
            pipePath.Preview(cursor);
            int count = 0;
            foreach (var piece in pipePath.Pieces)
            {
                if (piece.Existing != null && piece.Shape == piece.Existing.Shape) continue;
                var preview = GetPreview(count++);
                preview.Object.transform.position = gridSystem.GetCellCenterWorldPosition(piece.Center);
                preview.Object.GetComponent<CargoPipe>().ShowShape(piece.Shape, gridSystem.CellSize);
                preview.SetMaterial(pipePath.Valid ? validMaterial : invalidMaterial);
                preview.Object.SetActive(true);
            }
            for (int i = count; i < previews.Count; i++) previews[i].Object.SetActive(false);
            RememberPreview(cursor);
        }
        previewRoot.SetActive(true);
        bool finish = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        if (!finish && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (!pipePath.Valid) { hasPreviousClick = false; return; }
            finish = RegisterRouteClick(pipePath.End);
            if (!finish) pipePath.Pin();
        }
        if (finish && pipePath.Complete(cargoPipeDefinition))
        {
            completedPipeFrame = Time.frameCount;
            ExitCurrentMode();
        }
    }

    internal void StageDemolition(BuildingInstance building)
    {
        if (!IsDemolitionMode || invalidMaterial == null || building == null || !building.CanSelect ||
            building.GridSystem != gridSystem || demolitionSelection.ContainsKey(building)) return;
        demolitionSelection.Add(building, new DemolitionPreview(building, invalidMaterial));
    }

    public void BeginMove(IReadOnlyList<BuildingInstance> selection, BuildingInstance anchor)
    {
        if (UIBlocksInput || IsPlacementMode || anchor == null || !anchor.CanMove || selection.Count == 0) return;
        foreach (var b in selection)
            if (b == null || !b.CanMove || b.GridSystem != gridSystem) return;
        foreach (var b in selection)
            if (movingObjects.Add(b.gameObject)) moving.Add(b);
        moveAnchor = anchor;
        moveResources = new ResourceNode[moving.Count];
        currentMode = PlacementMode.Move;
        if (runtimeGrid != null) runtimeGrid.SetActive(true);
        CreatePreviewRoot();
        int portCount = 0;
        for (int i = 0; i < moving.Count; i++)
        {
            var building = moving[i];
            portCount += building.InputPortCount + building.OutputPortCount;
            var preview = GetPreview(i);
            preview.Object.transform.SetPositionAndRotation(building.transform.position, building.transform.rotation);
            preview.SetMaterial(validMaterial);
            building.SetMovePreview(true);
        }
        CreateIndicators(portCount);
        ShowMovePorts(0, 0, true);
        previewRoot.SetActive(true);
    }

    private void ShowMovePorts(int dx, int dz, bool valid)
    {
        // 회전과 컨베이어의 꺾임이 반영된 실제 포트에 그룹 이동량만 더한다.
        int index = 0;
        void Show(PlacedBuildingPort port, bool input)
        {
            var cell = new GridPosition(port.Cell.x + dx, port.Cell.z + dz);
            indicators.Show(index++, gridSystem, new PlacedBuildingPort(cell, port.Direction), input, valid);
        }
        foreach (var building in moving)
        {
            for (int i = 0; i < building.InputPortCount; i++) Show(building.GetInputPort(i), true);
            for (int i = 0; i < building.OutputPortCount; i++) Show(building.GetOutputPort(i), false);
        }
    }

    private void UpdateMove()
    {
        if (moveAnchor == null || moving.Exists(b => b == null || !b.CanMove))
        {
            ExitCurrentMode();
            return;
        }
        // UI 위나 그리드 밖에서는 마지막 홀로그램 위치를 유지한다.
        if (PointerOverUI() || !mouseSelector.TryGetMouseWorldPosition(out var point)) return;
        var target = gridSystem.GetCenteredPlacementOrigin(point, moveAnchor.Size);
        int dx = target.x - moveAnchor.Origin.x, dz = target.z - moveAnchor.Origin.z;
        GridPosition Destination(BuildingInstance b) => new(b.Origin.x + dx, b.Origin.z + dz);
        bool valid = true;
        for (int i = 0; i < moving.Count; i++)
        {
            var b = moving[i];
            var origin = Destination(b);
            valid &= gridSystem.CanRelocate(b, origin, movingObjects, out moveResources[i]);
            previews[i].Object.transform.SetPositionAndRotation(
                gridSystem.GetBuildingCenterWorldPosition(origin, b.Size), b.transform.rotation);
        }
        foreach (var preview in previews) preview.SetMaterial(valid ? validMaterial : invalidMaterial);
        ShowMovePorts(dx, dz, valid);
        if (!valid || !Mouse.current.leftButton.wasPressedThisFrame) return;

        // 모든 건물이 같은 거리만큼 이동하므로 서로의 원래 칸을 사용할 수 있다.
        foreach (var b in moving) gridSystem.ReleaseBuilding(b.gameObject);
        for (int i = 0; i < moving.Count; i++)
        {
            var b = moving[i];
            var origin = Destination(b);
            gridSystem.TryOccupy(origin, b.Size, b.gameObject);
            b.Relocate(origin, moveResources[i]);
        }
        completedMoveFrame = Time.frameCount;
        ExitCurrentMode();
    }

    private void EnterDemolitionMode()
    {
        if (IsDemolitionMode) return;
        ExitCurrentMode();
        currentMode = PlacementMode.Demolish;
        if (runtimeGrid != null)
        {
            runtimeGrid.SetActive(true);
            if (runtimeGrid.TryGetComponent(out RuntimeGridRenderer grid)) grid.SetDemolitionMode(true);
        }
        // 기존 선택을 먼저 넘겨받아 삭제 버튼이 처음부터 정확한 상태를 표시하게 한다.
        DemolitionStarted?.Invoke();
        DemolitionChanged?.Invoke();
    }

    public void ExitCurrentMode()
    {
        bool wasDemolishing = IsDemolitionMode;
        currentMode = PlacementMode.None;
        if (wasDemolishing)
        {
            if (runtimeGrid != null && runtimeGrid.TryGetComponent(out RuntimeGridRenderer grid))
                grid.SetDemolitionMode(false);
            ClearDemolitionSelection();
        }
        selectedBuilding = null;
        foreach (var building in moving)
            if (building != null) building.SetMovePreview(false);
        moving.Clear();
        movingObjects.Clear();
        moveAnchor = null;
        moveResources = null;
        pipePath = null;
        if (pipeButtons != null) pipeButtons.gameObject.SetActive(false);
        selectedConveyor = false;
        rotationSteps = 0;
        routeRotationSteps = 0;
        effectiveRotationSteps = 0;
        IsConveyorSnapped = false;
        snappedStartInput = null;
        snappedEndOutput = null;
        suppressEndSnap = false;
        conveyorPath.Clear();
        canCompleteConveyor = false;
        hasPreviousClick = false;
        if (previewRoot != null)
        {
            previewRoot.SetActive(false);
            Destroy(previewRoot);
        }
        previewRoot = null;
        indicators = null;
        previews.Clear();
        previewDirty = true;
        lastGridRevision = -1;
        if (runtimeGrid != null) runtimeGrid.SetActive(false);
    }

    private bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private void UpdateBuildPlacement()
    {
        if (selectedBuilding == null || previewRoot == null) return;
        var logistics = selectedBuilding as LogisticsBuildingDefinition;
        bool cargoNode = logistics != null && logistics.Type is LogisticsType.CargoInput or LogisticsType.CargoOutput;
        if (PointerOverUI() || !mouseSelector.TryGetMouseWorldPosition(out Vector3 mouseWorld, cargoNode))
        {
            previewRoot.SetActive(false);
            previewDirty = true;
            canCompleteConveyor = false;
            hasPreviousClick = false;
            return;
        }
        if (selectedConveyor)
        {
            UpdateConveyorPlacement(gridSystem.GetGridPosition(mouseWorld));
            return;
        }
        Vector2Int size = selectedBuilding.GetRotatedSize(rotationSteps);
        GridPosition origin = gridSystem.GetCenteredPlacementOrigin(mouseWorld, size);
        int placementRotation = rotationSteps;
        if (cargoNode)
            gridSystem.TrySnapCargoNode(mouseWorld, logistics, rotationSteps, out origin, out placementRotation);
        if (previewDirty || origin != lastPreviewCell || placementRotation != effectiveRotationSteps ||
            lastGridRevision != gridSystem.OccupancyVersion ||
            selectedBuilding is ProductionBuildingDefinition { RequiresResourceNode: true })
        {
            effectiveRotationSteps = placementRotation;
            Preview preview = GetPreview(0);
            preview.Object.transform.SetPositionAndRotation(gridSystem.GetBuildingCenterWorldPosition(origin, size), Quaternion.Euler(0f, placementRotation * 90f, 0f));
            bool valid = gridSystem.CanPlaceBuilding(origin, size, selectedBuilding, out _, placementRotation);
            preview.SetMaterial(valid ? validMaterial : invalidMaterial);
            indicators.ShowBuilding(gridSystem, selectedBuilding, origin, placementRotation, valid);
            RememberPreview(origin);
        }
        previewRoot.SetActive(true);
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryPlaceBuilding(origin, size, placementRotation, out _);
            previewDirty = true;
        }
    }

    private void UpdateConveyorPlacement(GridPosition cursor)
    {
        int rotation = conveyorPath.IsDrawing ? routeRotationSteps : rotationSteps;
        GridDirection snapped = default;
        IsConveyorSnapped = !conveyorPath.IsDrawing && TryGetAdjacentOutput(cursor, out snapped);
        if (IsConveyorSnapped) rotation = (int)snapped;
        if (effectiveRotationSteps != rotation) previewDirty = true;
        effectiveRotationSteps = rotation;
        if (previewDirty || cursor != lastPreviewCell || lastGridRevision != gridSystem.OccupancyVersion)
        {
            conveyorPath.BuildPreview(cursor, effectiveRotationSteps % 2 == 0);
            GridDirection fallback = ConveyorPreviewDirection;
            int last = conveyorPath.Cells.Count - 1;
            // 역방향은 마우스 쪽이 입구이고 첫 클릭 위치가 출구다.
            snappedStartInput = null;
            if (conveyorPath.IsReversed && TryGetAdjacentOutput(conveyorPath.Cells[0], out var source))
                snappedStartInput = GridDirectionUtility.Opposite(source);
            GridPosition end = conveyorPath.Cells[last];
            if (suppressEndSnap && end != suppressedEndCell) suppressEndSnap = false;
            GridDirection naturalOutput = conveyorPath.OutputDirection(last, fallback);
            // 첫 클릭 전에는 아직 자유로운 입구 쪽까지 네 방향의 수신 포트를 검사한다.
            GridDirection? inputSide = conveyorPath.IsDrawing || IsConveyorSnapped
                ? conveyorPath.InputSide(last, fallback) : null;
            snappedEndOutput = null;
            if (!conveyorPath.FixedOutput.HasValue && !suppressEndSnap &&
                TryGetAdjacentInput(end, inputSide, naturalOutput, out GridDirection endOutput) &&
                (!conveyorPath.IsDrawing || endOutput != naturalOutput))
                snappedEndOutput = endOutput;
            canCompleteConveyor = ValidateConveyorPath();
            for (int i = 0; i < conveyorPath.Cells.Count; i++)
            {
                GridDirection output = GetConveyorOutput(i, fallback);
                GridDirection input = GetConveyorInput(i, fallback);
                // A rejected backtracking route can have a U-turn. Keep its red preview finite.
                if (input == output) input = GridDirectionUtility.Opposite(output);
                Preview preview = GetPreview(i);
                preview.Object.transform.SetPositionAndRotation(gridSystem.GetCellCenterWorldPosition(conveyorPath.Cells[i]), Quaternion.Euler(0f, (int)output * 90f, 0f));
                preview.Geometry.Configure(GridDirectionUtility.Rotate(input, -(int)output), GridDirection.East, gridSystem.CellSize);
                preview.SetMaterial(canCompleteConveyor ? validMaterial : invalidMaterial);
                preview.Object.SetActive(true);
            }
            for (int i = conveyorPath.Cells.Count; i < previews.Count; i++) previews[i].Object.SetActive(false);
            indicators.Hide();
            indicators.Show(0, gridSystem, new PlacedBuildingPort(conveyorPath.Cells[0], GetConveyorInput(0, fallback)), true, canCompleteConveyor);
            indicators.Show(1, gridSystem, new PlacedBuildingPort(conveyorPath.Cells[last], GetConveyorOutput(last, fallback)), false, canCompleteConveyor);
            RememberPreview(cursor);
        }
        previewRoot.SetActive(true);
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && conveyorPath.IsDrawing)
        {
            TryCompleteConveyor();
            return;
        }
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (!conveyorPath.IsDrawing && !canCompleteConveyor) return;
        var cells = conveyorPath.Cells;
        bool doubleClick = RegisterRouteClick(conveyorPath.IsReversed ? cells[0] : cells[cells.Count - 1]);
        if (!conveyorPath.IsDrawing)
        {
            routeRotationSteps = effectiveRotationSteps;
            conveyorPath.Begin(cursor, IsConveyorSnapped ? GridDirectionUtility.Opposite(ConveyorPreviewDirection) : (GridDirection?)null,
                ConveyorPreviewDirection, snappedEndOutput);
            previewDirty = true;
        }
        else if (doubleClick)
        {
            TryCompleteConveyor();
            hasPreviousClick = false;
            return;
        }
        // 고정 직후에는 마우스가 움직일 때까지 보정된 끝점을 그대로 유지한다.
        else if (canCompleteConveyor)
            conveyorPath.PinWaypoint();
    }

    private bool RegisterRouteClick(GridPosition cursor)
    {
        Vector2 screenPosition = Mouse.current.position.ReadValue();
        bool doubleClick = hasPreviousClick && cursor == lastClickCell &&
            Time.unscaledTime - lastClickTime <= doubleClickInterval &&
            (screenPosition - lastClickPosition).sqrMagnitude <= doubleClickDistance * doubleClickDistance;
        hasPreviousClick = true;
        lastClickTime = Time.unscaledTime;
        lastClickPosition = screenPosition;
        lastClickCell = cursor;
        return doubleClick;
    }

    private void RememberPreview(GridPosition cursor)
    {
        lastPreviewCell = cursor;
        lastGridRevision = gridSystem.OccupancyVersion;
        previewDirty = false;
    }

    private bool TryGetAdjacentOutput(GridPosition cursor, out GridDirection direction)
    {
        // 수동 방향 또는 역방향 경로의 직선 연결을 우선한다.
        GridDirection preferred = conveyorPath.IsReversed
            ? conveyorPath.OutputDirection(0, ConveyorPreviewDirection) : (GridDirection)rotationSteps;
        for (int i = 0; i < 4; i++)
        {
            direction = GridDirectionUtility.Rotate(preferred, i);
            GridPosition offset = GridDirectionUtility.ToOffset(direction);
            GridPosition neighbour = new GridPosition(cursor.x - offset.x, cursor.z - offset.z);
            if (gridSystem.TryGetBuildingAt(neighbour, out GameObject target) && target != null &&
                target.TryGetComponent(out BuildingInstance instance) && instance.HasOutputAt(neighbour, direction))
                return true;
        }
        direction = default;
        return false;
    }

    private bool ValidateConveyorPath()
    {
        if (!conveyorPath.IsSimple || conveyorPath.Cells.Count == 0) return false;
        // R can rotate a single snapped segment back into its fixed input port.
        GridDirection fallback = ConveyorPreviewDirection;
        for (int i = 0; i < conveyorPath.Cells.Count; i++)
            if (GetConveyorInput(i, fallback) == GetConveyorOutput(i, fallback)) return false;
        foreach (GridPosition cell in conveyorPath.Cells)
            if (!gridSystem.CanPlaceBuilding(cell, Vector2Int.one, selectedBuilding, out _)) return false;
        return true;
    }

    private GridDirection GetConveyorInput(int index, GridDirection fallback)
    {
        if (index == 0 && snappedStartInput.HasValue) return snappedStartInput.Value;
        GridDirection input = conveyorPath.InputSide(index, fallback);
        // 한 칸 미리보기에서 수신 포트가 원래 입구 쪽이면 벨트를 뒤집는다.
        if (conveyorPath.Cells.Count == 1 && (conveyorPath.FixedOutput ?? snappedEndOutput) == input)
            return GridDirectionUtility.Opposite(input);
        return input;
    }

    private GridDirection GetConveyorOutput(int index, GridDirection fallback) =>
        index == conveyorPath.Cells.Count - 1 && snappedEndOutput.HasValue
            ? snappedEndOutput.Value : conveyorPath.OutputDirection(index, fallback);

    private bool TryGetAdjacentInput(GridPosition cursor, GridDirection? inputSide, GridDirection naturalOutput, out GridDirection direction)
    {
        // Prefer a straight connection, then a corner; never turn back into our own input.
        for (int i = 0; i < 4; i++)
        {
            direction = GridDirectionUtility.Rotate(naturalOutput, i);
            if (direction == inputSide) continue;
            GridPosition offset = GridDirectionUtility.ToOffset(direction);
            GridPosition neighbour = new GridPosition(cursor.x + offset.x, cursor.z + offset.z);
            if (gridSystem.TryGetBuildingAt(neighbour, out GameObject target) && target != null &&
                target.TryGetComponent(out BuildingInstance instance) && instance.HasInputAt(neighbour, GridDirectionUtility.Opposite(direction)))
                return true;
        }
        direction = default;
        return false;
    }

    public bool TryCompleteConveyor()
    {
        if (!IsDrawingConveyor || !canCompleteConveyor || !ValidateConveyorPath()) return false;
        constructionBatch.Clear();
        GridDirection fallback = GridDirectionUtility.FromRotationSteps(routeRotationSteps);
        for (int i = 0; i < conveyorPath.Cells.Count; i++)
        {
            GridDirection output = GetConveyorOutput(i, fallback);
            if (!TryPlaceBuilding(conveyorPath.Cells[i], Vector2Int.one, (int)output, out BuildingInstance instance))
            {
                foreach (GameObject building in constructionBatch)
                {
                    gridSystem.ReleaseBuilding(building);
                    building.SetActive(false);
                    Destroy(building);
                }
                constructionBatch.Clear();
                previewDirty = true;
                return false;
            }
            constructionBatch.Add(instance.gameObject);
            instance.GetComponent<Conveyor>().Configure(GetConveyorInput(i, fallback), output);
        }
        constructionBatch.Clear();
        conveyorPath.Clear();
        snappedStartInput = null;
        snappedEndOutput = null;
        suppressEndSnap = false;
        hasPreviousClick = false;
        canCompleteConveyor = false;
        previewDirty = true;
        previewRoot.SetActive(false);
        return true;
    }

    private bool TryPlaceBuilding(GridPosition origin, Vector2Int size, int rotation, out BuildingInstance instance)
    {
        instance = null;
        if (TravelBlocked || !gridSystem.CanPlaceBuilding(origin, size, selectedBuilding, out ResourceNode resource, rotation)) return false;
        GameObject building = Instantiate(selectedBuilding.BuildingPrefab,
            gridSystem.GetBuildingCenterWorldPosition(origin, size), Quaternion.Euler(0f, rotation * 90f, 0f));
        if (!building.TryGetComponent(out instance) || !gridSystem.TryOccupy(origin, size, building))
        {
            building.SetActive(false);
            Destroy(building);
            return false;
        }
        instance.Initialize(gridSystem, selectedBuilding, origin, size, rotation, resource);
        return true;
    }

    private void UpdateDemolition()
    {
        var mouse = Mouse.current;
        if (mouse == null || gridSystem == null || mouseSelector == null || invalidMaterial == null) return;
        bool pressed = mouse.leftButton.wasPressedThisFrame;
        if (!pressed && !mouse.leftButton.isPressed)
        {
            demolitionDrag = DemolitionDrag.None;
            return;
        }

        bool overUI = PointerOverUI();
        if (pressed) demolitionDrag = overUI ? DemolitionDrag.None : DemolitionDrag.Select;
        if (demolitionDrag == DemolitionDrag.None) return;
        if (overUI)
        {
            lastDemolitionPoint = null;
            return;
        }

        Vector2 point = mouse.position.ReadValue();
        bool changed = false;
        if (pressed || !lastDemolitionPoint.HasValue)
            changed = ApplyDemolitionDrag(point, firstPoint: pressed);
        else
        {
            // 빠른 드래그로 한 프레임 사이에 지나친 건물에도 같은 동작을 적용한다.
            Vector2 start = lastDemolitionPoint.Value;
            float distance = Vector2.Distance(start, point);
            if (distance < 3f) return;
            int steps = Mathf.CeilToInt(distance / 4f);
            for (int i = 0; i <= steps; i++)
                changed |= ApplyDemolitionDrag(Vector2.Lerp(start, point, (float)i / steps));
        }
        lastDemolitionPoint = point;
        if (changed) DemolitionChanged?.Invoke();
    }

    private bool ApplyDemolitionDrag(Vector2 point, bool firstPoint = false)
    {
        if (!mouseSelector.TryGetBuildingAtScreenPoint(point, out var building) || building == cargoElevator ||
            !gridSystem.HasBuilding(building.gameObject)) return false;

        // 선택된 건물에서 시작한 경우에만 버튼을 놓을 때까지 해제한다.
        bool selected = demolitionSelection.TryGetValue(building, out var preview);
        if (firstPoint && selected) demolitionDrag = DemolitionDrag.Deselect;
        bool shouldSelect = demolitionDrag == DemolitionDrag.Select;
        if (selected == shouldSelect) return false;

        if (selected)
        {
            demolitionSelection.Remove(building);
            preview.Restore();
        }
        else
            demolitionSelection.Add(building, new DemolitionPreview(building, invalidMaterial));
        return true;
    }

    private void RemoveBuildings(IEnumerable<BuildingInstance> buildings)
    {
        List<CargoPipe> removedPipes = null;
        foreach (var building in buildings)
        {
            if (building == null || building == cargoElevator || !building.CanSelect || building.GridSystem != gridSystem ||
                !gridSystem.ReleaseBuilding(building.gameObject)) continue;
            if (building.TryGetComponent(out CargoPipe pipe)) (removedPipes ??= new()).Add(pipe);
            building.gameObject.SetActive(false);
            Destroy(building.gameObject);
        }
        // 함께 철거되는 구간을 모두 비운 뒤 남은 이웃의 연결과 점유 칸을 갱신한다.
        if (removedPipes != null)
            foreach (var pipe in removedPipes) pipe.Disconnect(gridSystem);
    }

    internal void DemolishImmediately(IReadOnlyList<BuildingInstance> selection)
    {
        if (BlocksBuildingSelection || UIBlocksInput || gridSystem == null) return;
        if (currentMode == PlacementMode.PipeDirection) ExitCurrentMode();
        RemoveBuildings(selection);
    }

    public void ConfirmDemolition()
    {
        if (!IsDemolitionMode || UIBlocksInput || gridSystem == null || DemolitionCount == 0) return;
        RemoveBuildings(demolitionSelection.Keys);
        ClearDemolitionSelection();
    }

    private void ClearDemolitionSelection()
    {
        demolitionDrag = DemolitionDrag.None;
        foreach (var preview in demolitionSelection.Values) preview.Restore();
        demolitionSelection.Clear();
        DemolitionChanged?.Invoke();
    }

    private Preview GetPreview(int index)
    {
        while (previews.Count <= index)
        {
            var source = currentMode == PlacementMode.Move ? moving[previews.Count] : null;
            var definition = source != null ? source.Definition : selectedBuilding;
            GameObject prefab = definition.PreviewPrefab != null ? definition.PreviewPrefab : definition.BuildingPrefab;
            GameObject clone = Instantiate(prefab, previewRoot.transform);
            foreach (Collider collider in clone.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour is BuildingInstance || behaviour is ItemReceiver || behaviour is Miner) behaviour.enabled = false;
            foreach (Transform child in clone.GetComponentsInChildren<Transform>(true))
                if (child.name == "Arrow") child.gameObject.SetActive(false);
            ConveyorGeometry geometry = null;
            if (definition.UsesConveyorPath)
            {
                geometry = clone.AddComponent<ConveyorGeometry>();
                // 이동할 때는 배치된 벨트의 굽은 방향까지 그대로 보여 준다.
                if (source != null)
                    geometry.Configure(GridDirectionUtility.Rotate(source.GetInputPort(0).Direction, -source.RotationSteps),
                        GridDirectionUtility.Rotate(source.GetOutputPort(0).Direction, -source.RotationSteps), gridSystem.CellSize);
                else
                    geometry.Configure(GridDirection.West, GridDirection.East, gridSystem.CellSize);
            }
            Renderer[] renderers = clone.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            previews.Add(new Preview { Object = clone, Renderers = renderers, Geometry = geometry });
        }
        return previews[index];
    }

    private void OnDisable() => ExitCurrentMode();
}
