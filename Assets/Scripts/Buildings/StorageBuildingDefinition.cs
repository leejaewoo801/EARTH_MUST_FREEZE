using UnityEngine;

[CreateAssetMenu(fileName = "NewStorageBuilding", menuName = "Buildings/Storage Building", order = 2)]
public sealed class StorageBuildingDefinition : InputOutputBuildingDefinition
{
    // 용량의 단위는 슬롯이다. 한 슬롯의 수량은 아이템별 최대 스택을 따른다.
    [SerializeField, Min(1), Tooltip("저장 가능한 인벤토리 슬롯 수")] private int capacity = 30;
    public int Capacity => Mathf.Max(1, capacity);
}
