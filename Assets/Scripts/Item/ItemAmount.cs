using System;
using System.Collections.Generic;
using UnityEngine;

// 제작, 건설 및 연구에 사용하는 정적 수량이다. 런타임 스택 크기에 제한받지 않는다.
[Serializable]
public struct ItemAmount
{
    [SerializeField] private ItemDefinition item;
    [SerializeField, Min(1)] private int amount;

    public ItemDefinition Item => item;
    public int Amount => amount;
    public bool IsValid => item != null && amount > 0;

    public ItemAmount(ItemDefinition item, int amount)
    {
        this.item = item;
        this.amount = amount;
    }

    public static string Validate(IReadOnlyList<ItemAmount> entries, string label)
    {
        for (int i = 0; i < entries.Count; i++)
            if (!entries[i].IsValid) return $"{label} [{i}]에 아이템과 1 이상의 수량을 지정하세요.";
        return null;
    }
}
