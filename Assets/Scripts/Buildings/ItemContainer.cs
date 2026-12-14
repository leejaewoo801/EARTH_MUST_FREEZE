using System;
using System.Collections.Generic;
using UnityEngine;

// 통합 인벤토리와 분리된 생산 라인 완충 장치다.
[RequireComponent(typeof(BuildingInstance))]
public sealed class ItemContainer : ItemReceiver
{
    [SerializeField, HideInInspector] private ItemBuffer[] slots = Array.Empty<ItemBuffer>();
    private BuildingInstance building;
    private int maxItemsPerSlot;
    public IReadOnlyList<ItemBuffer> Slots => slots;
    public int SlotCount => slots.Length;
    public int MaxItemsPerSlot => maxItemsPerSlot;
    public int UsedSlotCount
    {
        get { int count = 0; foreach (var slot in slots) if (!slot.IsEmpty) count++; return count; }
    }
    public int StoredAmount
    {
        get { long count = 0; foreach (var slot in slots) count += slot.Amount; return (int)Math.Min(int.MaxValue, count); }
    }

    internal void InitializeInventory(BuildingInstance instance, StorageBuildingDefinition definition)
    {
        if (building != null) return;
        building = instance;
        maxItemsPerSlot = definition.MaxItemsPerSlot;
        int lastUsed = Array.FindLastIndex(slots, slot => slot != null && !slot.IsEmpty);
        Array.Resize(ref slots, Math.Max(definition.Capacity, lastUsed + 1));
        for (int i = 0; i < slots.Length; i++) slots[i] ??= new ItemBuffer();
    }

    private void Update()
    {
        if (building == null) return;
        // 기획서의 슬롯 번호 순서로 출고한다. 첫 슬롯의 출구가 막히면 대기한다.
        foreach (var slot in slots)
        {
            if (slot.IsEmpty) continue;
            building.TryPushOne(slot, conveyorOnly: true);
            break;
        }
    }

    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (!isActiveAndEnabled || building == null || !building.AcceptsFrom(sourceCell) ||
            item == null || amount <= 0) return 0;
        int remaining = amount;
        // 같은 아이템이 든 칸을 먼저 채우고, 빈 칸도 작은 번호부터 사용한다.
        for (int pass = 0; pass < 2 && remaining > 0; pass++)
        {
            foreach (var slot in slots)
            {
                if (pass == 0 ? slot.IsEmpty || slot.Item != item : !slot.IsEmpty) continue;
                remaining -= slot.Add(item, Math.Min(remaining, maxItemsPerSlot - slot.Amount));
                if (remaining == 0) break;
            }
        }
        return amount - remaining;
    }
}
