using System;
using UnityEngine;

[Serializable]
public class ItemBuffer
{
    [SerializeField, Min(1)] private int capacity = 10;
    [SerializeField] ItemDefinition item;
    [SerializeField, Min(0)] private int amount;

    public ItemDefinition Item => item;
    public int Amount => amount;
    public int Capacity => capacity;
    public bool IsEmpty => amount <= 0;
    public bool IsFull => amount >= capacity;

    // 지정 아이템을 넣을 수 있는지 검사
    public bool CanAdd(ItemDefinition incomingItem, int incomingAmount)
    {
        if (incomingItem == null || incomingAmount <= 0)
            return false;

        if (item != null && item != incomingItem)
            return false;

        return amount + incomingAmount <= capacity;
    }

    // 가능한 수량만큼 추가하고 실제 추가량 반환
    public int Add(ItemDefinition incomingItem, int incomingAmount)
    {
        if (incomingItem == null || incomingAmount <= 0)
            return 0;

        if (item != null && item != incomingItem)
            return 0;

        int freeSpace = capacity - amount;

        int acceptedAmount = Mathf.Min(freeSpace, incomingAmount);

        if (acceptedAmount <= 0)
            return 0;

        if (item == null)
            item = incomingItem;

        amount += acceptedAmount;

        return acceptedAmount;
    }

    // 가능한 만큼 제거하고 실제 제거량 반환
    public int Remove(int requestedAmount)
    {
        if (requestedAmount <= 0 || amount <= 0)
            return 0;

        int removedAmount = Mathf.Min(requestedAmount, amount);

        amount -= removedAmount;

        if (amount == 0)
            item = null;

        return requestedAmount;
    }
}
