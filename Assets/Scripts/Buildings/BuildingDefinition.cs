using System;
using System.Collections.Generic;
using UnityEngine;

// 모든 건물이 공유하는 배치와 표시 데이터만 직렬화한다.
public abstract class BuildingDefinition : FactoryDefinition
{
    // 생산·가공·저장·구조물 모두 같은 설비 분류를 사용한다.
    [SerializeField] private BuildingCategory category = BuildingCategory.Unassigned;
    public BuildingCategory Category => category;

    [Header("Basic")]
    [SerializeField] private string buildingName;
    [SerializeField] private GameObject buildingPrefab;
    [SerializeField] private GameObject previewPrefab;
    [SerializeField] private Vector2Int size = Vector2Int.one;

    [Header("UI")]
    [SerializeField] private Sprite icon;

    public string BuildingName => buildingName;
    public GameObject BuildingPrefab => buildingPrefab;
    public GameObject PreviewPrefab => previewPrefab;
    public Vector2Int Size => size;
    public Sprite Icon => icon;

    // 지원하지 않는 포트는 직렬화 필드 없이 빈 목록을 반환한다.
    public virtual IReadOnlyList<BuildingPort> InputPorts => Array.Empty<BuildingPort>();
    public virtual IReadOnlyList<BuildingPort> OutputPorts => Array.Empty<BuildingPort>();
    public Vector2Int GetRotatedSize(int steps) => steps % 2 == 0 ? size : new Vector2Int(size.y, size.x);

    // 입력과 출력이 한 칸의 같은 면에 겹치거나 내부로 연결되면 배치 전에 알려 준다.
    public bool TryValidatePorts(out string error)
    {
        if ((this is InputOutputBuildingDefinition && InputPorts.Count == 0) ||
            (this is not StructureBuildingDefinition && OutputPorts.Count == 0))
        {
            error = "이 건물 종류에서 사용하는 포트는 각각 하나 이상 필요합니다.";
            return false;
        }

        // 기존 벨트 경로는 1×1 직선 포트를 기준으로 시작한 뒤 코너를 결정한다.
        if (buildingPrefab != null && buildingPrefab.TryGetComponent<Conveyor>(out _) &&
            (size != Vector2Int.one || InputPorts.Count != 1 || OutputPorts.Count != 1 ||
             InputPorts[0].Direction != GridDirection.West || OutputPorts[0].Direction != GridDirection.East))
        {
            error = "컨베이어 경로는 1×1 건물의 서쪽 입력 1개와 동쪽 출력 1개가 필요합니다.";
            return false;
        }
        var occupied = new HashSet<(GridPosition, GridDirection)>();
        return CheckPorts(InputPorts, "입력", occupied, out error) &&
               CheckPorts(OutputPorts, "출력", occupied, out error);
    }

    private bool CheckPorts(IReadOnlyList<BuildingPort> ports, string label,
        HashSet<(GridPosition, GridDirection)> occupied, out string error)
    {
        for (int i = 0; i < ports.Count; i++)
        {
            BuildingPort port = ports[i];
            if (!port.IsValid(size))
            {
                error = $"{label} 포트 [{i}] {port.LocalCell}은 건물 가장자리에서 밖을 향해야 합니다.";
                return false;
            }
            if (!occupied.Add((port.LocalCell, port.Direction)))
            {
                error = $"{label} 포트 [{i}]의 칸과 방향이 다른 포트와 겹칩니다.";
                return false;
            }
        }
        error = null;
        return true;
    }

    protected virtual void OnValidate()
    {
        size.x = Mathf.Max(1, size.x);
        size.y = Mathf.Max(1, size.y);
    }
}
