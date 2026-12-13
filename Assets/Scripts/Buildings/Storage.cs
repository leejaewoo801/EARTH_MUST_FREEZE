using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
public class Storage : ItemReceiver
{
    // 기존 프리팹의 데이터는 설치 시 보존하고, 새 창고의 크기는 정의에서 받는다.
    [SerializeField, HideInInspector] private ItemBuffer[] slots = Array.Empty<ItemBuffer>();
    [SerializeField, HideInInspector] private ItemBuffer storageBuffer;
    private BuildingInstance buildingInstance;
    // 같은 슬롯에 A, B, A 순서의 두 A가 합쳐져도 입고 순서를 잃지 않는다.
    private readonly Queue<(int slot, int count)> arrivals = new();
    private int deliveredFromHead;

    public IReadOnlyList<ItemBuffer> Slots => slots;
    public int SlotCount => slots.Length;
    public int UsedSlotCount
    {
        get { int count = 0; foreach (ItemBuffer slot in slots) if (!slot.IsEmpty) count++; return count; }
    }
    public int StoredAmount
    {
        get { long count = 0; foreach (ItemBuffer slot in slots) count += slot.Amount; return (int)Math.Min(int.MaxValue, count); }
    }
    public ItemDefinition StoredItem => arrivals.Count > 0 ? slots[arrivals.Peek().slot].Item : null;
    public int Capacity => SlotCount;

    internal void InitializeInventory(int capacity)
    {
        if (buildingInstance != null) return;
        buildingInstance = GetComponent<BuildingInstance>();
        // 이전 형식에 이미 들어 있는 물품은 입고 기록이 없어 슬롯 순서로 복원한다.
        // 설정 용량을 줄인 경우에도 기존 물품이 담긴 칸을 잘라내지 않는다.
        int lastUsed = slots == null ? -1 : Array.FindLastIndex(slots, s => s != null && !s.IsEmpty);
        Array.Resize(ref slots, Math.Max(capacity, lastUsed + 1));
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] ??= new ItemBuffer();
            if (!slots[i].IsEmpty) arrivals.Enqueue((i, slots[i].Amount));
        }
        MigrateLegacyBuffer();
    }

    private void Update()
    {
        if (buildingInstance == null || !buildingInstance.IsInitialized) return;
        MigrateLegacyBuffer();
        if (arrivals.Count == 0) return;
        // 맨 앞 물품을 전달하지 못하면 뒤의 물품도 대기한다.
        var head = arrivals.Peek();
        if (!buildingInstance.TryPushOne(slots[head.slot], conveyorOnly: true)) return;
        deliveredFromHead++;
        if (deliveredFromHead == head.count)
        {
            arrivals.Dequeue();
            deliveredFromHead = 0;
        }
    }

    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (!isActiveAndEnabled || buildingInstance == null || !buildingInstance.IsInitialized ||
            !buildingInstance.AcceptsFrom(sourceCell))
            return 0;
        return Store(item, amount);
    }

    private int Store(ItemDefinition item, int amount)
    {
        if (item == null || amount <= 0) return 0;
        int remaining = amount;
        // 빈 칸을 쓰기 전에 같은 종류의 스택을 먼저 채운다.
        for (int i = 0; i < slots.Length && remaining > 0; i++)
            if (!slots[i].IsEmpty && slots[i].Item == item) remaining -= AddToSlot(i, item, remaining);
        for (int i = 0; i < slots.Length && remaining > 0; i++)
            if (slots[i].IsEmpty) remaining -= AddToSlot(i, item, remaining);
        return amount - remaining;
    }

    private int AddToSlot(int index, ItemDefinition item, int amount)
    {
        int accepted = slots[index].Add(item, amount);
        if (accepted > 0) arrivals.Enqueue((index, accepted));
        return accepted;
    }

    private void MigrateLegacyBuffer()
    {
        if (storageBuffer != null && !storageBuffer.IsEmpty)
            storageBuffer.Remove(Store(storageBuffer.Item, storageBuffer.Amount));
    }
}
