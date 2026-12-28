using System;
using System.Collections.Generic;
using UnityEngine;

// 통합 인벤토리와 분리된 생산 라인 완충 장치다.
[RequireComponent(typeof(BuildingInstance))]
public sealed class ItemContainer : ItemReceiver
{
    [SerializeField, HideInInspector] private ItemBuffer[] slots = Array.Empty<ItemBuffer>();
    private BuildingState building;
    public IReadOnlyList<ItemBuffer> Slots => slots;
    public int SlotCount => slots.Length;
    public int MaxItemsPerSlot => building?.Container.MaxItemsPerSlot ?? 0;
    public int UsedSlotCount => building?.Container.UsedSlotCount ?? 0;
    public int StoredAmount => building?.Container.StoredAmount ?? 0;

    internal void Bind(BuildingState instance, StorageBuildingDefinition definition)
    {
        building = instance;
        building.Container ??= new ContainerState(slots, definition);
        slots = building.Container.Slots;
    }

    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell) =>
        isActiveAndEnabled && building != null ? building.Receive(item, amount, sourceCell, false) : 0;
}

// 같은 슬롯 배열을 화면과 물류 처리에서 읽는다.
internal sealed class ContainerState
{
    private ItemBuffer[] slots;
    private int maxItemsPerSlot;
    internal ItemBuffer[] Slots => slots;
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

    internal ContainerState(ItemBuffer[] initial, StorageBuildingDefinition definition)
    {
        slots = initial;
        maxItemsPerSlot = definition.MaxItemsPerSlot;
        int lastUsed = Array.FindLastIndex(slots, slot => slot != null && !slot.IsEmpty);
        Array.Resize(ref slots, Math.Max(definition.Capacity, lastUsed + 1));
        for (int i = 0; i < slots.Length; i++) slots[i] ??= new ItemBuffer();
    }

    internal void Tick(BuildingState building)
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

    internal int Receive(ItemDefinition item, int amount)
    {
        int remaining = amount;
        // 화면의 좌상단부터 빈칸 또는 같은 아이템을 더 담을 수 있는 칸을 사용한다.
        foreach (var slot in slots)
        {
            remaining -= slot.Add(item, Math.Min(remaining, maxItemsPerSlot - slot.Amount));
            if (remaining == 0) break;
        }
        return amount - remaining;
    }
}
