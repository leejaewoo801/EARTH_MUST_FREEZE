using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class BuildingPlacementManager : MonoBehaviour
{
    public enum PlacementMode { None, Build, Demolish }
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
    private GridDirection? snappedEndOutput;
    private bool suppressEndSnap;
    private GridPosition suppressedEndCell;
    private GameObject previewRoot;
    private PlacementDirectionIndicators indicators;
    private readonly List<Preview> previews = new();
    private readonly ConveyorPath conveyorPath = new();
    private readonly List<GameObject> constructionBatch = new();
    private bool previewDirty = true;
    private GridPosition lastPreviewCell;
    private int lastGridRevision = -1;
    private bool canCompleteConveyor;
    private bool hasPreviousClick;
    private float lastClickTime;
    private Vector2 lastClickPosition;
    private GridPosition lastClickCell;

    public HotbarSlot[] Hotbar => hotbar;
    public const int HotbarSize = 10;
    public bool UIBlocksInput { get; set; }
    public event Action HotbarChanged;
    private static readonly Key[] hotbarKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
    public static Key HotbarKey(int index) => hotbarKeys[index];
    public BuildingDefinition SelectedBuilding => selectedBuilding;
    public bool IsBuildMode => currentMode == PlacementMode.Build;
    public bool IsPlacementMode => currentMode != PlacementMode.None;
    public GridDirection ConveyorPreviewDirection => GridDirectionUtility.FromRotationSteps(effectiveRotationSteps);
    public bool IsConveyorSnapped { get; private set; }
    public bool IsConveyorEndSnapped => snappedEndOutput.HasValue;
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

    private void Awake()
    {
        Array.Resize(ref hotbar, HotbarSize);
        for (int i = 0; i < HotbarSize; i++)
        {
            if (hotbar[i] == null) hotbar[i] = new HotbarSlot();
            hotbar[i].key = HotbarKey(i);
        }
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
        if (runtimeGrid != null) runtimeGrid.SetActive(IsBuildMode);
    }

    private void Update()
    {
        if (UIBlocksInput) return;
        HandleHotbarInput();
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.xKey.wasPressedThisFrame) EnterDemolitionMode();
        if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
            (cameraController != null && cameraController.WasShortRightClickThisFrame))
        {
            ExitCurrentMode();
            return;
        }
        if (currentMode == PlacementMode.Build)
        {
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                RotatePlacement();
            }
            UpdateBuildPlacement();
        }
        else if (currentMode == PlacementMode.Demolish)
            UpdateDemolition();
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
        if (selectedConveyor && IsConveyorEndSnapped)
        {
            suppressEndSnap = true;
            suppressedEndCell = lastPreviewCell;
            snappedEndOutput = null;
        }
        else if (IsDrawingConveyor) routeRotationSteps = (routeRotationSteps + 1) % 4;
        else rotationSteps = (rotationSteps + 1) % 4;
        previewDirty = true;
    }

    public void EnterBuildMode(BuildingDefinition definition)
    {
        ExitCurrentMode();
        if (definition == null || definition.BuildingPrefab == null || gridSystem == null || mouseSelector == null)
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
        selectedBuilding = definition;
        selectedConveyor = definition.BuildingPrefab.TryGetComponent<Conveyor>(out _);
        currentMode = PlacementMode.Build;
        if (runtimeGrid != null) runtimeGrid.SetActive(true);
        previewRoot = new GameObject("Building Holograms");
        previewRoot.transform.SetParent(transform, false);
        previewRoot.SetActive(false);
        GameObject ports = new GameObject("Hologram Ports");
        ports.transform.SetParent(previewRoot.transform, false);
        indicators = ports.AddComponent<PlacementDirectionIndicators>();
        // 긴 벨트는 양 끝만, 일반 건물은 실제 포트 수만큼 표시한다.
        indicators.Initialize(validMaterial, selectedConveyor ? 2 : definition.InputPorts.Count + definition.OutputPorts.Count);
        previewDirty = true;
    }

    private void EnterDemolitionMode()
    {
        ExitCurrentMode();
        currentMode = PlacementMode.Demolish;
        if (runtimeGrid != null) runtimeGrid.SetActive(true);
    }

    public void ExitCurrentMode()
    {
        currentMode = PlacementMode.None;
        selectedBuilding = null;
        selectedConveyor = false;
        rotationSteps = 0;
        routeRotationSteps = 0;
        effectiveRotationSteps = 0;
        IsConveyorSnapped = false;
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
        if (PointerOverUI() || !mouseSelector.TryGetMouseWorldPosition(out Vector3 mouseWorld))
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
        if (previewDirty || origin != lastPreviewCell || lastGridRevision != gridSystem.OccupancyVersion ||
            selectedBuilding is ProductionBuildingDefinition { RequiresResourceNode: true })
        {
            Preview preview = GetPreview(0);
            preview.Object.transform.SetPositionAndRotation(gridSystem.GetBuildingCenterWorldPosition(origin, size), Quaternion.Euler(0f, rotationSteps * 90f, 0f));
            bool valid = gridSystem.CanPlaceBuilding(origin, size, selectedBuilding, out _);
            preview.SetMaterial(valid ? validMaterial : invalidMaterial);
            indicators.ShowBuilding(gridSystem, selectedBuilding, origin, rotationSteps, valid);
            RememberPreview(origin);
        }
        previewRoot.SetActive(true);
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryPlaceBuilding(origin, size, rotationSteps, out _);
            previewDirty = true;
        }
    }

    private void UpdateConveyorPlacement(GridPosition cursor)
    {
        if (suppressEndSnap && cursor != suppressedEndCell) suppressEndSnap = false;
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
            GridDirection naturalOutput = conveyorPath.OutputDirection(last, fallback);
            snappedEndOutput = null;
            if (!suppressEndSnap && TryGetAdjacentInput(cursor, conveyorPath.InputSide(last, fallback), naturalOutput, out GridDirection endOutput) && endOutput != naturalOutput)
                snappedEndOutput = endOutput;
            canCompleteConveyor = ValidateConveyorPath();
            for (int i = 0; i < conveyorPath.Cells.Count; i++)
            {
                GridDirection output = GetConveyorOutput(i, fallback);
                GridDirection input = conveyorPath.InputSide(i, fallback);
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
            indicators.Show(0, gridSystem, new PlacedBuildingPort(conveyorPath.Cells[0], conveyorPath.InputSide(0, fallback)), true, canCompleteConveyor);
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
        Vector2 screenPosition = Mouse.current.position.ReadValue();
        bool doubleClick = hasPreviousClick && cursor == lastClickCell &&
            Time.unscaledTime - lastClickTime <= doubleClickInterval &&
            (screenPosition - lastClickPosition).sqrMagnitude <= doubleClickDistance * doubleClickDistance;
        if (!conveyorPath.IsDrawing)
        {
            if (!canCompleteConveyor) return;
            routeRotationSteps = effectiveRotationSteps;
            conveyorPath.Begin(cursor, IsConveyorSnapped ? GridDirectionUtility.Opposite(ConveyorPreviewDirection) : (GridDirection?)null);
        }
        else if (doubleClick)
        {
            TryCompleteConveyor();
            hasPreviousClick = false;
            return;
        }
        else if (canCompleteConveyor)
            conveyorPath.PinWaypoint();
        hasPreviousClick = true;
        lastClickTime = Time.unscaledTime;
        lastClickPosition = screenPosition;
        lastClickCell = cursor;
        previewDirty = true;
    }

    private void RememberPreview(GridPosition cursor)
    {
        lastPreviewCell = cursor;
        lastGridRevision = gridSystem.OccupancyVersion;
        previewDirty = false;
    }

    private bool TryGetAdjacentOutput(GridPosition cursor, out GridDirection direction)
    {
        // Prefer the manually chosen direction when two buildings face the same cell.
        for (int i = 0; i < 4; i++)
        {
            direction = GridDirectionUtility.FromRotationSteps(rotationSteps + i);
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
            if (conveyorPath.InputSide(i, fallback) == GetConveyorOutput(i, fallback)) return false;
        foreach (GridPosition cell in conveyorPath.Cells)
            if (!gridSystem.CanPlaceBuilding(cell, Vector2Int.one, selectedBuilding, out _)) return false;
        return true;
    }

    private GridDirection GetConveyorOutput(int index, GridDirection fallback) =>
        index == conveyorPath.Cells.Count - 1 && snappedEndOutput.HasValue
            ? snappedEndOutput.Value : conveyorPath.OutputDirection(index, fallback);

    private bool TryGetAdjacentInput(GridPosition cursor, GridDirection inputSide, GridDirection naturalOutput, out GridDirection direction)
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
            instance.GetComponent<Conveyor>().Configure(conveyorPath.InputSide(i, fallback), output);
        }
        constructionBatch.Clear();
        conveyorPath.Clear();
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
        if (!gridSystem.CanPlaceBuilding(origin, size, selectedBuilding, out ResourceNode resource)) return false;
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
        if (gridSystem == null || mouseSelector == null || PointerOverUI() || Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame || !mouseSelector.TryGetMouseGridPosition(out GridPosition cell)) return;
        if (gridSystem.TryRemoveBuilding(cell, out GameObject building))
        {
            building.SetActive(false);
            Destroy(building);
        }
    }

    private Preview GetPreview(int index)
    {
        while (previews.Count <= index)
        {
            GameObject prefab = selectedBuilding.PreviewPrefab != null ? selectedBuilding.PreviewPrefab : selectedBuilding.BuildingPrefab;
            GameObject clone = Instantiate(prefab, previewRoot.transform);
            foreach (Collider collider in clone.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour is BuildingInstance || behaviour is ItemReceiver || behaviour is Extractor) behaviour.enabled = false;
            foreach (Transform child in clone.GetComponentsInChildren<Transform>(true))
                if (child.name == "Arrow") child.gameObject.SetActive(false);
            ConveyorGeometry geometry = null;
            if (selectedConveyor)
            {
                geometry = clone.AddComponent<ConveyorGeometry>();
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
