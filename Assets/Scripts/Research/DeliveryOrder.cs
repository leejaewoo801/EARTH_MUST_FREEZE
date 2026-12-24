using System;
using System.Collections.Generic;

// 한 단계의 납품 상태. 마일스톤과 ResearchLevelData.Requirements가 같은 규칙을 사용한다.
public sealed class DeliveryOrder
{
    private readonly Dictionary<ItemDefinition, int> required = new();
    private readonly Dictionary<ItemDefinition, int> delivered = new();
    private int outstanding;

    public DeliveryOrder(IEnumerable<ItemAmount> requirements)
    {
        foreach (var entry in requirements)
        {
            if (!entry.IsValid) throw new ArgumentException("납품 재료와 수량을 확인하세요.", nameof(requirements));
            required.TryGetValue(entry.Item, out int count);
            required[entry.Item] = checked(count + entry.Amount);
        }
        outstanding = required.Count;
    }

    public bool Approved { get; private set; }
    public bool CanApprove => !Approved && required.Count > 0 && outstanding == 0;
    public int Delivered(ItemDefinition item) => item != null && delivered.TryGetValue(item, out int n) ? n : 0;

    // 반환값만 벨트에서 차감한다. 납품은 인벤토리의 스택 제한을 받지 않는다.
    public int Deliver(ItemDefinition item, int amount)
    {
        if (Approved || item == null || amount <= 0 || !required.TryGetValue(item, out int target)) return 0;
        int current = Delivered(item);
        int accepted = Math.Min(amount, target - current);
        if (accepted == 0) return 0;
        delivered[item] = current + accepted;
        if (delivered[item] == target) outstanding--;
        return accepted;
    }

    public bool TryApprove()
    {
        if (!CanApprove) return false;
        Approved = true;
        return true;
    }
}
