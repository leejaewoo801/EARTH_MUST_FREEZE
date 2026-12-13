using System;
using UnityEngine;

/// <summary>One inventory slot: one item type, bounded by that item's maximum stack.</summary>
[Serializable]
public class ItemBuffer
{
    [SerializeField] private ItemDefinition item;
    [SerializeField, Min(0)] private int amount;

    public ItemDefinition Item => item;
    public int Amount => amount;
    public int Capacity => item != null ? item.MaxStack : 0;
    public bool IsEmpty => amount <= 0;
    public bool IsFull => !IsEmpty && amount >= Capacity;

    public bool CanAdd(ItemDefinition incomingItem, int incomingAmount)
    {
        return incomingItem != null && incomingAmount > 0 &&
            (IsEmpty || item == incomingItem) && incomingAmount <= incomingItem.MaxStack - amount;
    }

    public int Add(ItemDefinition incomingItem, int incomingAmount)
    {
        if (incomingItem == null || incomingAmount <= 0 || (!IsEmpty && item != incomingItem))
            return 0;
        int accepted = Mathf.Min(Mathf.Max(0, incomingItem.MaxStack - amount), incomingAmount);
        if (accepted == 0) return 0;
        item = incomingItem;
        amount += accepted;
        return accepted;
    }

    public int Remove(int requestedAmount)
    {
        if (requestedAmount <= 0 || IsEmpty) return 0;
        int removed = Mathf.Min(amount, requestedAmount);
        amount -= removed;
        if (amount == 0) item = null;
        return removed;
    }
}
