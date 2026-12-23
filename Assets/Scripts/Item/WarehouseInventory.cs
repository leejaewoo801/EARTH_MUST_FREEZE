using System;
using System.Collections.Generic;

// 종류마다 공유 아이템 정의와 수량만 보관한다. 컨테이너의 슬롯/스택 제한은 적용하지 않는다.
public sealed class WarehouseInventory
{
    private readonly Dictionary<ItemDefinition, int> amounts = new();
    private readonly Dictionary<ItemDefinition, (int minimum, int maximum)> limits = new();

    public int Capacity { get; private set; }
    public int Total { get; private set; }
    public int TypeCount => amounts.Count;
    public event Action Changed;

    public void SetCapacity(int capacity)
    {
        capacity = Math.Max(0, capacity);
        if (Capacity == capacity) return;
        // 저장소가 끊겨 초과 상태가 되더라도 기존 재고는 보존한다.
        Capacity = capacity;
        Changed?.Invoke();
    }

    public bool SetLimits(ItemDefinition item, int minimum, int maximum)
    {
        if (item == null || minimum < 0 || maximum < minimum) return false;
        if (minimum == 0 && maximum == int.MaxValue) limits.Remove(item);
        else limits[item] = (minimum, maximum);
        return true;
    }

    public int GetAmount(ItemDefinition item) =>
        item != null && amounts.TryGetValue(item, out int count) ? count : 0;

    public int AvailableForOutput(ItemDefinition item)
    {
        if (item == null) return 0;
        int minimum = limits.TryGetValue(item, out var limit) ? limit.minimum : 0;
        return Math.Max(0, GetAmount(item) - minimum);
    }

    public int AvailableForInput(ItemDefinition item)
    {
        if (item == null || Total >= Capacity) return 0;
        int free = Capacity - Total;
        return limits.TryGetValue(item, out var limit)
            ? Math.Clamp(limit.maximum - GetAmount(item), 0, free) : free;
    }

    // 실제로 입고/출고한 수량을 반환한다.
    public int Add(ItemDefinition item, int requested)
    {
        if (item == null || requested <= 0 || Total >= Capacity) return 0;
        int current = GetAmount(item);
        int accepted = Math.Min(requested, AvailableForInput(item));
        if (accepted <= 0) return 0;
        amounts[item] = current + accepted;
        Total += accepted;
        Changed?.Invoke();
        return accepted;
    }

    public int Remove(ItemDefinition item, int requested)
    {
        if (item == null || requested <= 0 || !amounts.TryGetValue(item, out int current)) return 0;
        int removed = Math.Min(requested, AvailableForOutput(item));
        if (removed <= 0) return 0;
        if (removed == current) amounts.Remove(item);
        else amounts[item] = current - removed;
        Total -= removed;
        Changed?.Invoke();
        return removed;
    }

    public void CopyTo(List<ItemAmount> items)
    {
        items.Clear();
        foreach (var entry in amounts) items.Add(new ItemAmount(entry.Key, entry.Value));
    }
}
