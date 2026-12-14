using UnityEngine;

// 납품에만 아이템 소모가 있으며 나머지는 생산 기록을 조건으로 삼는다.
public enum MilestoneRequirementType
{
    [InspectorName("아이템 납품 및 소모")] Delivery = 0,
    [InspectorName("누적 생산량 달성")] CumulativeProduction = 1,
    [InspectorName("최초 생산")] FirstProduction = 2
}
