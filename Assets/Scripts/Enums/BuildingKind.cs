using UnityEngine;

// 클래스가 결정하는 최상위 분류다. 기존 BuildingCategory 번호와 무관하다.
public enum BuildingKind
{
    [InspectorName("자원 채취 건물")] Production = 0,
    [InspectorName("가공 건물")] Processing = 1,
    [InspectorName("물류 건물")] Logistics = 2,
    [InspectorName("연구 건물")] Research = 3,
    [InspectorName("기반 시설")] Infrastructure = 4,
    [InspectorName("건설 구조물")] Structure = 5
}
