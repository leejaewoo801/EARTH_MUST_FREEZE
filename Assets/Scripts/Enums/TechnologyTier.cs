using UnityEngine;

// 아이템, 건물, 제작법의 공통 요구 티어다. 비교 순서를 유지하며 새 번호를 뒤에 추가한다.
public enum TechnologyTier
{
    [InspectorName("0티어 (초기 기술)")] Tier0 = 0, // 초기 기술
    [InspectorName("1티어")] Tier1 = 1, // 기술 단계 1
    [InspectorName("2티어")] Tier2 = 2, // 기술 단계 2
    [InspectorName("3티어")] Tier3 = 3, // 기술 단계 3
    [InspectorName("4티어")] Tier4 = 4, // 기술 단계 4
    [InspectorName("5티어")] Tier5 = 5, // 기술 단계 5
    [InspectorName("6티어")] Tier6 = 6, // 기술 단계 6
    [InspectorName("7티어")] Tier7 = 7, // 기술 단계 7
    [InspectorName("8티어")] Tier8 = 8, // 기술 단계 8
    [InspectorName("9티어")] Tier9 = 9 // 기술 단계 9
}
