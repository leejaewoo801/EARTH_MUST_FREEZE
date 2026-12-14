using UnityEngine;

[CreateAssetMenu(fileName = "NewStorageBuilding", menuName = "Factory/Buildings/Storage Building", order = 3)]
public sealed class StorageBuildingDefinition : LogisticsBuildingDefinition
{
    [Header("Storage")]
    [SerializeField] private StorageType storageType;
    // 아이템별 최대 스택과 슬롯별 상한을 모두 적용한다.
    [SerializeField, Min(1), Tooltip("독립형 컨테이너의 저장 슬롯 수")] private int capacity = 10;
    [SerializeField, Min(1)] private int maxItemsPerSlot = 100;

    public override LogisticsType Type => LogisticsType.Storage;
    public StorageType StorageMode => storageType;
    public bool IsContainer => storageType == StorageType.Container;
    public override bool UsesInputPorts => IsContainer;
    public override bool UsesOutputPorts => IsContainer;
    public override bool UsesCargoNetwork => !IsContainer;
    public override bool RequiresCargoNetwork => !IsContainer;
    public override bool AddsInventoryCapacity => !IsContainer;
    public int Capacity => IsContainer ? Mathf.Max(1, capacity) : 0;
    public int MaxItemsPerSlot => IsContainer ? maxItemsPerSlot : 0;

    protected override string GetPortCountError() => IsContainer && (InputPorts.Count == 0 || OutputPorts.Count == 0)
        ? "독립형 컨테이너는 입력과 출력이 각각 하나 이상 필요합니다." : null;

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null) return error;
        return IsContainer && (capacity < 1 || maxItemsPerSlot < 1) ? "슬롯 수와 슬롯당 수량은 1 이상이어야 합니다." : null;
    }
}
