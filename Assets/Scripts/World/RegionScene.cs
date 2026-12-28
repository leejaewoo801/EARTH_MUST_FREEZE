using System;
using UnityEngine;

// 리소스 패치와 RuntimeGridRenderer가 Awake에서 경계를 읽기 전에 그리드를 설정한다.
[DefaultExecutionOrder(-500)]
public sealed class RegionScene : MonoBehaviour
{
    public RegionDefinition definition;
    public GridSystem grid;
    public GameObject runtimeGrid;
    [Tooltip("Unity Plane 전용. 지형으로 교체하면 비워 둔다.")]
    public Transform plane;
    public Transform buildings, conveyors, resources, environment;
    public Transform elevatorAnchor, cameraAnchor;
    public BuildingInstance elevator { get; private set; }

    private void Awake()
    {
        var manager = FindAnyObjectByType<WorldManager>();
        if (manager == null || definition == null || grid == null ||
            !manager.State.TryGetRegion(definition.regionId, out var state) ||
            state.Definition != definition || definition.sceneName != gameObject.scene.name) return;
        grid.Bind(this, state);
        ApplyLayout();
    }

    // 기본 Plane은 10×10 유닛이다. 셀의 최소 모서리부터 전체 폭의 절반만큼 이동한다.
    public void ApplyLayout()
    {
        var origin = definition.gridOrigin;
        float cell = definition.cellSize;
        var span = (Vector2)definition.gridSize * cell;
        if (plane != null)
        {
            plane.localScale = new Vector3(span.x / 10, 1, span.y / 10);
            plane.position = new Vector3(origin.x * cell + span.x / 2, grid.transform.position.y,
                origin.y * cell + span.y / 2);
        }
        var p = definition.elevatorPosition;
        elevatorAnchor.position = new Vector3((p.x + 0.5f) * cell, grid.transform.position.y, (p.z + 0.5f) * cell);
    }

    internal Transform ParentFor(BuildingDefinition building) => building.UsesConveyorPath ? conveyors : buildings;

    internal void Populate(RegionState region, LogisticsBuildingDefinition facility)
    {
        if (grid == null || grid.SceneView != this || grid.Region != region || buildings == null ||
            conveyors == null || elevatorAnchor == null || cameraAnchor == null || runtimeGrid == null)
            throw new InvalidOperationException("지역 씬 연결을 확인하세요.");

        if (!region.Visited)
        {
            var origin = grid.GetCenteredPlacementOrigin(elevatorAnchor.position, facility.Size);
            if (!grid.CanPlace(origin, facility.Size)) throw new InvalidOperationException("엘리베이터 위치가 경계 밖입니다.");
            var go = Instantiate(facility.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, facility.Size),
                Quaternion.identity, buildings);
            elevator = go.GetComponent<BuildingInstance>();
            if (elevator == null || !grid.TryOccupy(origin, facility.Size, go))
                throw new InvalidOperationException("화물 엘리베이터를 설치할 수 없습니다.");
            elevator.Initialize(grid, facility, origin, facility.Size, 0, null);
            region.CameraPosition = cameraAnchor.position;
            region.CameraAngles = new Vector2(cameraAnchor.eulerAngles.x, cameraAnchor.eulerAngles.y);
        }
        else
        {
            foreach (var state in region.Buildings) Restore(state);
            if (elevator == null) throw new InvalidOperationException("엘리베이터를 복원할 수 없습니다.");
        }
        grid.SyncCargo();
    }

    private void Restore(BuildingState state)
    {
        var definition = state.Definition;
        var go = Instantiate(definition.BuildingPrefab, ParentFor(definition));
        if (go.TryGetComponent(out CargoPipe pipe))
            pipe.Restore(grid, state);
        else
        {
            if (!grid.TryOccupy(state.Origin, state.Size, go))
                throw new InvalidOperationException($"점유 복원 실패 {definition.name} {state.Origin}");
            go.transform.SetPositionAndRotation(grid.GetBuildingCenterWorldPosition(state.Origin, state.Size),
                Quaternion.Euler(0, state.RotationSteps * 90, 0));
        }
        var view = go.GetComponent<BuildingInstance>();
        grid.TryGetResourceNode(state.Origin, out var node);
        view.Bind(grid, state, state.Mining != null ? node : null, true);
        if (definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoElevator }) elevator = view;
    }
}
