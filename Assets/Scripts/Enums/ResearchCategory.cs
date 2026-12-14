using UnityEngine;

// 연구 계통 분류다. 원본의 미지정도 보존한다.
public enum ResearchCategory
{
    [InspectorName("미지정")] Unassigned = -1,
    [InspectorName("채굴 효율")] MiningEfficiency = 0,
    [InspectorName("추출 효율")] ExtractionEfficiency = 1,
    [InspectorName("기초 가공 효율")] BasicProcessingEfficiency = 2,
    [InspectorName("합금 주조 효율")] AlloyCastingEfficiency = 3,
    [InspectorName("심화 가공 효율")] AdvancedProcessingEfficiency = 4,
    [InspectorName("운송 효율")] TransportEfficiency = 5,
    [InspectorName("환경 안정화")] EnvironmentalStabilization = 6
}
