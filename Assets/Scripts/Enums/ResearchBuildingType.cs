using UnityEngine;

// 연구를 담당하는 시설의 기능이다.
public enum ResearchBuildingType
{
    [InspectorName("중앙 기술 개발 센터")] Central = 0,
    [InspectorName("채굴 기술 센터")] Mining = 1,
    [InspectorName("자원 분석 센터")] ResourceAnalysis = 2,
    [InspectorName("기초 공학 센터")] BasicEngineering = 3,
    [InspectorName("금속 공학 센터")] MetalEngineering = 4,
    [InspectorName("첨단 공학 센터")] AdvancedEngineering = 5,
    [InspectorName("물류 관제 센터")] Logistics = 6,
    [InspectorName("환경 공학 센터")] EnvironmentalEngineering = 7
}
