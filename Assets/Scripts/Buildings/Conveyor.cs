using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
public class Conveyor : ItemReceiver
{
    public enum ConveyorFlowType { Straight, TurnLeft, TurnRight }
    [Header("Conveyor Type")]
    [SerializeField] private ConveyorFlowType flowType;
    [Header("Movement")]
    [SerializeField, Min(0.01f)] private float transferInterval = 0.5f;
    [Header("Buffer")]
    [SerializeField] private ItemBuffer itemBuffer = new();
    [Header("Visual Path")]
    [SerializeField] private Transform inputPoint;
    [SerializeField] private Transform curvePoint;
    [SerializeField] private Transform outputPoint;
    [SerializeField] private Transform visualParent;

    private BuildingInstance buildingInstance;
    private BeltState state;
    private GameObject itemVisual;
    private ItemDefinition visualizedItem;
    private GridDirection localInput = GridDirection.West;
    private GridDirection localOutput = GridDirection.East;
    private float cellSize = 1f;

    public ItemDefinition CurrentItem => itemBuffer.Item;
    internal bool IsItemVisual(Transform child) => itemVisual != null && child.IsChildOf(itemVisual.transform);
    public int StoredAmount => itemBuffer.Amount;
    public GridDirection InputSide => GridDirectionUtility.Rotate(localInput, buildingInstance != null ? buildingInstance.RotationSteps : 0);
    public GridDirection OutputDirection => GridDirectionUtility.Rotate(localOutput, buildingInstance != null ? buildingInstance.RotationSteps : 0);
    public ConveyorFlowType FlowType => flowType;
    public float TransportRate => 1f / Mathf.Max(0.01f, transferInterval);
    public float TransferProgress => state?.Progress ?? 0;

    internal void Bind(BuildingState building, int itemsPerMinute)
    {
        transferInterval = 60f / Mathf.Max(1, itemsPerMinute);
        state = building.Belt ??= new BeltState(itemBuffer, transferInterval);
        itemBuffer = state.Buffer;
    }

    private void Awake()
    {
        buildingInstance = GetComponent<BuildingInstance>();
        localInput = DirectionOf(inputPoint, GridDirection.West);
        localOutput = DirectionOf(outputPoint, GridDirection.East);
    }

    public void Configure(GridDirection inputSide, GridDirection outputDirection)
    {
        var state = buildingInstance.State;
        if (state != null && state.Definition.UsesConveyorPath)
        {
            state.Inputs[0] = new PlacedBuildingPort(state.Origin, inputSide);
            state.Outputs[0] = new PlacedBuildingPort(state.Origin, outputDirection);
        }
        int rotation = buildingInstance.RotationSteps;
        localInput = GridDirectionUtility.Rotate(inputSide, -rotation);
        localOutput = GridDirectionUtility.Rotate(outputDirection, -rotation);
        cellSize = buildingInstance.GridSystem != null ? buildingInstance.GridSystem.CellSize : 1f;
        GridDirection travel = GridDirectionUtility.Opposite(inputSide);
        flowType = travel == outputDirection ? ConveyorFlowType.Straight :
            GridDirectionUtility.Rotate(travel, 1) == outputDirection ? ConveyorFlowType.TurnRight : ConveyorFlowType.TurnLeft;
        if (inputPoint != null) inputPoint.position = transform.TransformPoint(ConveyorGeometry.Evaluate(localInput, localOutput, 0f, cellSize, 0.45f * cellSize));
        if (curvePoint != null) curvePoint.position = transform.TransformPoint(Vector3.up * (0.45f * cellSize));
        if (outputPoint != null) outputPoint.position = transform.TransformPoint(ConveyorGeometry.Evaluate(localInput, localOutput, 1f, cellSize, 0.45f * cellSize));
        ConveyorGeometry geometry = GetComponent<ConveyorGeometry>();
        if (geometry == null) geometry = gameObject.AddComponent<ConveyorGeometry>();
        geometry.Configure(localInput, localOutput, cellSize);
    }

    // GameCore에서 한 번 이동한 결과만 그린다.
    private void LateUpdate()
    {
        if (state == null || itemBuffer.IsEmpty)
        {
            if (itemVisual != null && itemVisual.activeSelf) itemVisual.SetActive(false);
            return;
        }
        EnsureItemVisual();
        UpdateItemVisualPosition();
    }

    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (!isActiveAndEnabled || state == null) return 0;
        int received = buildingInstance.State.Receive(item, amount, sourceCell, false);
        if (received > 0)
        {
            EnsureItemVisual();
            UpdateItemVisualPosition();
        }
        return received;
    }

    private GridDirection DirectionOf(Transform point, GridDirection fallback)
    {
        if (point == null) return fallback;
        Vector3 local = transform.InverseTransformPoint(point.position);
        if (Mathf.Abs(local.x) > Mathf.Abs(local.z))
            return local.x >= 0f ? GridDirection.East : GridDirection.West;
        return local.z >= 0f ? GridDirection.North : GridDirection.South;
    }

    private void EnsureItemVisual()
    {
        if (visualizedItem != itemBuffer.Item)
        {
            if (itemVisual != null) Destroy(itemVisual);
            itemVisual = null;
            visualizedItem = itemBuffer.Item;
        }
        if (itemVisual == null && visualizedItem.WorldVisualPrefab != null)
        {
            // Keep item transforms close to their belt; older prefabs have an offset visual root.
            Transform parent = visualParent != null ? visualParent : transform;
            if (parent != transform)
            {
                parent.localPosition = Vector3.zero;
                parent.localRotation = Quaternion.identity;
            }
            itemVisual = Instantiate(visualizedItem.WorldVisualPrefab, parent);
            buildingInstance.HideIfMoving(itemVisual);
            foreach (Collider collider in itemVisual.GetComponentsInChildren<Collider>())
                collider.enabled = false;
        }
        if (itemVisual != null) itemVisual.SetActive(true);
    }

    private void UpdateItemVisualPosition()
    {
        if (itemVisual == null) return;
        itemVisual.transform.position = transform.TransformPoint(
            ConveyorGeometry.Evaluate(localInput, localOutput, TransferProgress, cellSize, 0.45f * cellSize));
        Vector3 tangent = ConveyorGeometry.EvaluateTangent(localInput, localOutput, TransferProgress);
        itemVisual.transform.rotation = transform.rotation * Quaternion.FromToRotation(Vector3.right, tangent) *
            visualizedItem.WorldVisualPrefab.transform.localRotation;
    }

    private void OnValidate() => transferInterval = Mathf.Max(0.01f, transferInterval);
    private void OnDestroy()
    {
        if (itemVisual != null) Destroy(itemVisual);
    }
}
