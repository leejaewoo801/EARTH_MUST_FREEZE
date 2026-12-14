using UnityEngine;

// 생산 라인 내부의 저장과 화물망 용량 확장을 구분한다.
public enum StorageType
{
    [InspectorName("독립형 컨테이너")] Container = 0,
    [InspectorName("통합 인벤토리 확장")] InventoryExpansion = 1
}
