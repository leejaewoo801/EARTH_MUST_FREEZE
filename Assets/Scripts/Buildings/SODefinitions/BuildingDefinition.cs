using System;
using System.Collections.Generic;
using UnityEngine;

// 모든 건물이 공유하는 배치와 표시 데이터만 직렬화한다.
public abstract class BuildingDefinition : UnlockableDefinition
{
    // 최상위 분류는 실제 클래스에서 결정한다. 기존 설비 용도 번호는 그대로 유지한다.
    public abstract BuildingKind Kind { get; }
    [SerializeField] private BuildingCategory category = BuildingCategory.Unassigned;
    public BuildingCategory Category => category;

    [Header("Basic")]
    [SerializeField] private string buildingName;
    [SerializeField] private GameObject buildingPrefab;
    [SerializeField] private GameObject previewPrefab;
    [SerializeField, Tooltip("회전 전 그리드 크기 (X, Z)")] private Vector2Int size = Vector2Int.one;

    [Header("UI")]
    [SerializeField] private Sprite icon;

    [Header("Construction")]
    [SerializeField] private ItemAmount[] constructionCosts = Array.Empty<ItemAmount>();
    [SerializeField] private bool playerBuildable = true;
    [SerializeField] private bool limitWorldCount;
    [SerializeField, Min(1)] private int maxWorldCount = 1;
    [Header("Environmental Risk")]
    [SerializeField, Tooltip("위험도에 따른 신규 건설 제한 적용")] private bool limitNewConstruction = true;
    [SerializeField, Tooltip("기존 시설의 생산 페널티 적용")] private bool penalizeExistingFacilities;

    protected override string CodePrefix => "BLD";
    public override string DisplayName => buildingName;
    public string BuildingName => buildingName;
    public GameObject BuildingPrefab => buildingPrefab;
    // 병합기와 분배기도 Conveyor로 운송하지만 포트는 건물 정의에 고정된다.
    public bool UsesConveyorPath => this is LogisticsBuildingDefinition { Type: LogisticsType.Conveyor };
    public GameObject PreviewPrefab => previewPrefab;
    public Vector2Int Size => size;
    public Sprite Icon => icon;
    public IReadOnlyList<ItemAmount> ConstructionCosts => constructionCosts;
    public bool PlayerBuildable => playerBuildable;
    public bool LimitWorldCount => limitWorldCount;
    public int MaxWorldCount => maxWorldCount;
    public bool LimitNewConstruction => limitNewConstruction;
    public bool PenalizeExistingFacilities => penalizeExistingFacilities;

    // 새 정의의 초기값에만 적용한다. 저장된 값을 로드할 때 덮어쓰지 않는다.
    protected virtual void Reset()
    {
        limitWorldCount = Kind == BuildingKind.Research;
        penalizeExistingFacilities = Kind == BuildingKind.Production || Kind == BuildingKind.Processing;
    }

    // 제작법의 Building이 기준이며 이 목록은 설비 쪽에서 편집하는 역참조다.
    public virtual IReadOnlyList<ProcessingRecipeDefinition> SupportedRecipes => Array.Empty<ProcessingRecipeDefinition>();
    public virtual bool SupportsRecipe(ProcessingRecipeDefinition recipe)
    {
        if (recipe == null || recipe.Building != this) return false;
        foreach (var supported in SupportedRecipes)
            if (supported == recipe) return true;
        return false;
    }

    public override string GetValidationError()
    {
        if (!TryValidatePorts(out string error)) return error;
        error = base.GetValidationError() ?? ItemAmount.Validate(constructionCosts, "건설 재료");
        if (error != null) return error;
        if (limitWorldCount && maxWorldCount < 1) return "월드 설치 한도는 1 이상이어야 합니다.";
        for (int i = 0; i < SupportedRecipes.Count; i++)
        {
            var recipe = SupportedRecipes[i];
            if (recipe == null || recipe.Building != this)
                return $"지원 제작법 [{i}]의 사용 건물을 확인하세요.";
            for (int j = 0; j < i; j++)
                if (SupportedRecipes[j] == recipe) return $"지원 제작법 [{i}]이 중복됩니다.";
        }
        return null;
    }

    // 지원하지 않는 포트는 직렬화 필드 없이 빈 목록을 반환한다.
    public virtual IReadOnlyList<BuildingPort> InputPorts => Array.Empty<BuildingPort>();
    public virtual IReadOnlyList<BuildingPort> OutputPorts => Array.Empty<BuildingPort>();
    public Vector2Int GetRotatedSize(int steps) => steps % 2 == 0 ? size : new Vector2Int(size.y, size.x);

    // 유형마다 필요한 포트만 요구한다. 허용하지 않는 방향은 빈 목록으로 노출한다.
    protected abstract string GetPortCountError();

    public bool TryValidatePorts(out string error)
    {
        if (size.x < 1 || size.y < 1)
        {
            error = "건물의 가로와 세로는 1칸 이상이어야 합니다.";
            return false;
        }
        error = GetPortCountError();
        if (error != null) return false;

        // 기존 벨트 경로는 1×1 직선 포트를 기준으로 시작한 뒤 코너를 결정한다.
        if (UsesConveyorPath && buildingPrefab != null && !buildingPrefab.TryGetComponent<Conveyor>(out _))
        {
            error = "컨베이어 벨트 프리팹에는 Conveyor 컴포넌트가 필요합니다.";
            return false;
        }
        if (UsesConveyorPath &&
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
