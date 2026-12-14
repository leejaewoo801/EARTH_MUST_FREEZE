using UnityEngine;

// 일반 기반 시설에는 안정화 전용 필드를 표시하지 않는다.
public enum InfrastructureType
{
    [InspectorName("일반 기반 시설")] General = 0,
    [InspectorName("환경 안정화 장치")] EnvironmentalStabilizer = 1
}
