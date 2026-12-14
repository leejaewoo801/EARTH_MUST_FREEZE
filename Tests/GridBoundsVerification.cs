// Unity Pipeline 플레이 모드에서 실제 그리드와 바닥을 복제해 검사한다.
using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class GridBoundsVerification
{
    public static object Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("플레이 모드가 필요합니다.");
        var original = Object.FindFirstObjectByType<GridSystem>();
        var fixture = new GameObject("Grid bounds test");
        fixture.SetActive(false);
        int checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            checks++;
        }
        try
        {
            var grid = Object.Instantiate(original, fixture.transform);
            grid.transform.position = new Vector3(123, 3, -456);
            var settings = new SerializedObject(grid);
            settings.FindProperty("minX").intValue = -5;
            settings.FindProperty("maxX").intValue = 2;
            settings.FindProperty("minZ").intValue = -3;
            settings.FindProperty("maxZ").intValue = 1;
            settings.FindProperty("cellSize").floatValue = 2;
            settings.ApplyModifiedPropertiesWithoutUndo();

            var renderer = grid.GetComponentInChildren<RuntimeGridRenderer>(true);
            var visuals = new SerializedObject(renderer);
            var floor = visuals.FindProperty("ground");
            var ground = Object.Instantiate((Transform)floor.objectReferenceValue, fixture.transform);
            floor.objectReferenceValue = ground;
            visuals.ApplyModifiedPropertiesWithoutUndo();
            renderer.gameObject.SetActive(true);
            fixture.SetActive(true);
            Physics.SyncTransforms();

            Check(grid.Width == 8 && grid.Height == 5, "양 끝 칸 포함");
            Check(grid.GetWorldPosition(default) == new Vector3(0, 3, 0), "월드 원점 고정");
            Check(grid.GetGridPosition(new Vector3(-0.01f, 0, -2.01f)) == new GridPosition(-1, -2), "음수 내림");
            var min = new GridPosition(-5, -3);
            var size = new Vector2Int(8, 5);
            Check(grid.GetCenteredPlacementOrigin(grid.GetBuildingCenterWorldPosition(min, size), size) == min, "중앙 배치");
            Check(grid.CanPlace(min, size) && grid.IsValidGridPosition(new GridPosition(2, 1)), "경계 내부");
            Check(!grid.CanPlace(min, size + Vector2Int.right) && !grid.CanPlace(min, size + Vector2Int.up) &&
                !grid.IsValidGridPosition(new GridPosition(-6, 0)) && !grid.IsValidGridPosition(new GridPosition(0, -4)), "경계 외부");
            Check(grid.TryOccupy(min, size, fixture) && !grid.CanPlace(new GridPosition(2, 1), Vector2Int.one) &&
                grid.ReleaseBuilding(fixture) && grid.CanPlace(min, size), "점유와 해제");
            var bounds = renderer.GetComponent<MeshRenderer>().bounds;
            Check(Mathf.Abs(bounds.min.x + 10) < 0.02f && Mathf.Abs(bounds.max.x - 6) < 0.02f &&
                Mathf.Abs(bounds.min.z + 6) < 0.02f && Mathf.Abs(bounds.max.z - 4) < 0.02f, "그리드 메시 범위");
            var collider = ground.GetComponent<Collider>();
            Check(collider.Raycast(new Ray(new Vector3(-9, 10, -5), Vector3.down), out var hit, 20) &&
                grid.GetGridPosition(hit.point) == min && Mathf.Approximately(hit.point.y, 3), "음수 좌표 바닥 선택");
            return new { passed = true, checks };
        }
        finally { Object.DestroyImmediate(fixture); }
    }
}
