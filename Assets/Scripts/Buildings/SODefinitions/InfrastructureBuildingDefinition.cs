using System;
using System.Collections.Generic;
using UnityEngine;

// 안정화 범위는 그리드의 가로와 세로 칸 수다. 미가동 단계인 0레벨은 범위와 소비량이 0일 수 있다.
[Serializable]
public sealed class StabilizationLevelData
{
    [SerializeField, Min(0)] private int level;
    [SerializeField, Min(0)] private float strength;
    [SerializeField] private Vector2Int range;
    [SerializeField, Min(0), Tooltip("한 주기에 소비하는 개수")] private int consumption;

    public int Level => level;
    public float Strength => strength;
    public Vector2Int Range => range;
    public int Consumption => consumption;
}

[CreateAssetMenu(fileName = "NewInfrastructureBuilding", menuName = "Factory/Buildings/Infrastructure Building", order = 5)]
public sealed class InfrastructureBuildingDefinition : InputOutputBuildingDefinition
{
    [Header("Infrastructure")]
    [SerializeField] private InfrastructureType infrastructureType;
    [Header("Environmental Stabilizer")]
    [SerializeField] private ItemDefinition consumedItem;
    [SerializeField] private List<StabilizationLevelData> stabilizationLevels = new();
    [SerializeField, Min(0.01f)] private float consumptionIntervalSeconds = 60f;
    [SerializeField, Min(0)] private float maxEmergencySeconds = 600f;
    [SerializeField, Min(0), Tooltip("정상 가동 1초당 회복하는 비상 가동 시간(초)")] private float recoveryRatio = 0.5f;
    [SerializeField] private ResearchDefinition relatedResearch;

    public override BuildingKind Kind => BuildingKind.Infrastructure;
    public InfrastructureType Type => infrastructureType;
    public bool IsStabilizer => Type == InfrastructureType.EnvironmentalStabilizer;
    public override bool UsesOutputPorts => !IsStabilizer;
    public ItemDefinition ConsumedItem => consumedItem;
    public IReadOnlyList<StabilizationLevelData> StabilizationLevels => stabilizationLevels;
    public float ConsumptionIntervalSeconds => consumptionIntervalSeconds;
    public float MaxEmergencySeconds => maxEmergencySeconds;
    public float RecoveryRatio => recoveryRatio;
    public ResearchDefinition RelatedResearch => relatedResearch;

    protected override string GetPortCountError() =>
        IsStabilizer && InputPorts.Count == 0 ? "환경 안정화 장치는 입력이 필요합니다." : null;

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null || !IsStabilizer) return error;
        if (consumedItem == null || stabilizationLevels.Count == 0) return "소비 아이템과 안정화 단계를 지정하세요.";
        if (!float.IsFinite(consumptionIntervalSeconds) || !float.IsFinite(maxEmergencySeconds) ||
            !float.IsFinite(recoveryRatio) || consumptionIntervalSeconds <= 0 || maxEmergencySeconds < 0 || recoveryRatio < 0)
            return "소비 간격, 비상 가동 시간과 회복 비율을 확인하세요.";
        for (int i = 0; i < stabilizationLevels.Count; i++)
        {
            var entry = stabilizationLevels[i];
            if (entry == null || entry.Level != i) return $"안정화 단계 [{i}]의 레벨을 확인하세요. 0부터 순서대로 입력합니다.";
            int min = i == 0 ? 0 : 1;
            if (entry.Range.x < min || entry.Range.y < min || entry.Consumption < min ||
                !float.IsFinite(entry.Strength) || entry.Strength < 0f)
                return $"안정화 단계 [{i}]의 성능, 범위와 소비량을 확인하세요.";
        }
        return null;
    }
}
