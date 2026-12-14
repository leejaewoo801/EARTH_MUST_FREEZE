using System;
using System.Collections.Generic;
using UnityEngine;

// 연구 계통과 납품 설정만 정의하고 진행도는 저장하지 않는다.
[CreateAssetMenu(fileName = "NewResearchBuilding", menuName = "Factory/Buildings/Research Building", order = 4)]
public sealed class ResearchBuildingDefinition : BuildingDefinition
{
    [Header("Research")]
    [SerializeField] private ResearchBuildingType researchBuildingType;
    [SerializeField] private bool isMilestoneFacility;
    [SerializeField] private ResearchDefinition[] supportedResearch = Array.Empty<ResearchDefinition>();
    [SerializeField, Tooltip("남은 재료를 화물망을 통해 통합 인벤토리에 입고할 수 있습니다.")]
    private bool sendSurplusToCargoNetwork;
    [SerializeField] private BuildingPort[] inputPorts = { new(0, 0, GridDirection.West) };

    public override BuildingKind Kind => BuildingKind.Research;
    public ResearchBuildingType Type => researchBuildingType;
    public bool IsMilestoneFacility => isMilestoneFacility;
    public IReadOnlyList<ResearchDefinition> SupportedResearch => supportedResearch;
    public bool SendSurplusToCargoNetwork => sendSurplusToCargoNetwork;
    public override IReadOnlyList<BuildingPort> InputPorts => inputPorts;

    protected override string GetPortCountError() => InputPorts.Count == 0 ? "연구 시설은 입력이 필요합니다." : null;

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null) return error;
        foreach (var research in supportedResearch)
            if (research == null || research.ResearchBuilding != this) return "지원 연구의 담당 건물을 확인하세요.";
        return null;
    }
}
