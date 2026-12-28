using UnityEngine;
using UnityEngine.InputSystem;

public class GridMouseSelector : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private GridSystem gridSystem;
    [SerializeField] private LayerMask groundLayerMask;

    [SerializeField] private float maxRayDistance = 1000f;
    public GridSystem Grid => gridSystem;
    internal void Bind(GridSystem grid) => gridSystem = grid;
    public Camera ViewCamera => mainCamera;

    // 마우스가 가리키는 실제 월드 좌표를 반환
    public bool TryGetMouseWorldPosition(out Vector3 worldPosition, bool includePipeSurface = false)
    {
        worldPosition = default;

        return Mouse.current != null && TryGetWorldPosition(Mouse.current.position.ReadValue(), out worldPosition, includePipeSurface);
    }

    private bool TryGetWorldPosition(Vector2 mousePosition, out Vector3 worldPosition, bool includePipeSurface = false)
    {
        worldPosition = default;
        if (mainCamera == null || gridSystem == null) return false;

        Ray ray = mainCamera.ScreenPointToRay(mousePosition);

        if (includePipeSurface && Physics.Raycast(ray, out var surface, maxRayDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            CargoPipePath.IsSource(surface.collider.GetComponentInParent<BuildingInstance>()))
        {
            // Move just inside the face to resolve exact cell boundaries consistently.
            worldPosition = surface.point - surface.normal * (gridSystem.CellSize * 0.001f);
            return true;
        }

        if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, groundLayerMask))
            return false;

        GridPosition gridPosition = gridSystem.GetGridPosition(hit.point);

        if (!gridSystem.IsValidGridPosition(gridPosition))
            return false;

        worldPosition = hit.point;

        return true;
    }

    // 마우스가 가리키는 그리드 좌표 반환
    public bool TryGetMouseGridPosition(out GridPosition gridPosition)
    {
        gridPosition = default;

        if (!TryGetMouseWorldPosition(out Vector3 worldPosition))
            return false;

        gridPosition = gridSystem.GetGridPosition(worldPosition);

        return true;
    }
    public bool TryGetMouseBuilding(out BuildingInstance building)
    {
        building = null;
        return Mouse.current != null && TryGetBuildingAtScreenPoint(Mouse.current.position.ReadValue(), out building);
    }

    public bool TryGetBuildingAtScreenPoint(Vector2 point, out BuildingInstance building)
    {
        building = null;
        if (mainCamera == null || gridSystem == null) return false;
        Ray ray = mainCamera.ScreenPointToRay(point);
        if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            building = hit.collider.GetComponentInParent<BuildingInstance>();
            if (building != null && building.IsInitialized) return true;
        }
        if (TryGetWorldPosition(point, out var world) && gridSystem.TryGetBuildingAt(gridSystem.GetGridPosition(world), out GameObject target))
            building = target != null ? target.GetComponent<BuildingInstance>() : null;
        return building != null && building.IsInitialized;
    }
}
