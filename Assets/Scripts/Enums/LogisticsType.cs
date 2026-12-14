using UnityEngine;

// 물류 설비의 기능에 따라 사용할 포트와 설정을 구분한다.
public enum LogisticsType
{
    [InspectorName("일반 물류")] General = 0,
    [InspectorName("컨베이어 벨트")] Conveyor = 1,
    [InspectorName("병합기")] Merger = 2,
    [InspectorName("분배기")] Splitter = 3,
    [InspectorName("화물 엘리베이터")] CargoElevator = 4,
    [InspectorName("대형 화물 파이프")] CargoPipe = 5,
    [InspectorName("화물 입고 노드")] CargoInput = 6,
    [InspectorName("화물 출고 노드")] CargoOutput = 7,
    [InspectorName("저장 시설")] Storage = 8
}
