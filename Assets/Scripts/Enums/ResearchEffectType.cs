using UnityEngine;

// 속도와 수율은 누적 증가량이 아니라 기본 성능 대비 최종 배율이다.
public enum ResearchEffectType
{
    [InspectorName("생산 속도 (배율)")] ProductionSpeed = 0,
    [InspectorName("생산 수율 (배율)")] ProductionYield = 1,
    [InspectorName("운송량 (개/분)")] TransportCapacity = 2,
    [InspectorName("최대 안정화 레벨")] StabilizationLevel = 3
}
