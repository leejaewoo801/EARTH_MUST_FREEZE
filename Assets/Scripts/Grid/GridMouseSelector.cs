using UnityEngine;
using UnityEngine.InputSystem;

public class GridMouseSelector : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private GridSystem gridSystem;
    [SerializeField] private LayerMask groundLayerMask;

    [SerializeField] private float maxRayDistance = 1000f;

    // 마우스가 가리키는 실제 월드 좌표를 반환
    public bool TryGetMouseWorldPosition(out Vector3 worldPosition)
    {
        worldPosition = default;

        if (mainCamera == null || gridSystem == null || Mouse.current == null)
            return false;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        Ray ray = mainCamera.ScreenPointToRay(mousePosition);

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
        if (mainCamera == null || gridSystem == null || Mouse.current == null) return false;
        Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            building = hit.collider.GetComponentInParent<BuildingInstance>();
            if (building != null && building.IsInitialized) return true;
        }
        if (TryGetMouseGridPosition(out GridPosition cell) && gridSystem.TryGetBuildingAt(cell, out GameObject target))
            building = target != null ? target.GetComponent<BuildingInstance>() : null;
        return building != null && building.IsInitialized;
    }
}
