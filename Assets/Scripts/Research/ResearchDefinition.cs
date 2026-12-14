using System;
using System.Collections.Generic;
using UnityEngine;

// 연구 계통 하나를 정의한다. Lv.0은 연구 전 상태이며 단계 수는 목록으로 결정한다.
[CreateAssetMenu(fileName = "NewResearch", menuName = "Factory/Research Definition")]
public sealed class ResearchDefinition : FactoryDefinition
{
    [Header("Research")]
    [SerializeField] private string researchName;
    [SerializeField] private Sprite icon;
    [SerializeField] private ResearchCategory category = ResearchCategory.Unassigned;
    [SerializeField] private ResearchBuildingDefinition researchBuilding;
    [SerializeField] private BuildingDefinition[] targetBuildings = Array.Empty<BuildingDefinition>();
    [SerializeField] private ResearchLevelData[] levels = Array.Empty<ResearchLevelData>();

    protected override string CodePrefix => "RSC";
    public override string DisplayName => researchName;
    public Sprite Icon => icon;
    public ResearchCategory Category => category;
    public ResearchBuildingDefinition ResearchBuilding => researchBuilding;
    public IReadOnlyList<BuildingDefinition> TargetBuildings => targetBuildings;
    public IReadOnlyList<ResearchLevelData> Levels => levels;

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null) return error;
        for (int i = 0; i < levels.Length; i++)
        {
            if (levels[i] == null || levels[i].Level != i) return $"연구 단계 [{i}]의 레벨을 확인하세요. 0부터 순서대로 입력합니다.";
            error = levels[i].GetValidationError();
            if (error != null) return $"Lv.{i} {error}";
        }
        if (levels.Length == 0) return "연구 전 기본 상태인 Lv.0부터 설정하세요.";
        if (researchBuilding == null) return "연구를 담당할 건물을 지정하세요.";
        foreach (var target in targetBuildings)
            if (target == null) return "비어 있는 연구 대상 건물이 있습니다.";
        foreach (var supported in researchBuilding.SupportedResearch)
            if (supported == this) return null;
        return "담당 건물의 지원 연구에 이 연구를 추가하세요.";
    }
}
