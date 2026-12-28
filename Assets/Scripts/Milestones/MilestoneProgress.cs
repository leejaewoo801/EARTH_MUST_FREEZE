using System.Collections.Generic;
using System.Linq;

// 월드가 소유한다. 건물 철거, 목표 변경, 상세 창 닫기로 납품 내역이 사라지지 않는다.
public sealed class MilestoneProgress
{
    private readonly ProgressionCatalog catalog;
    private readonly HashSet<MilestoneDefinition> completed = new();
    private readonly List<MilestoneDefinition> available = new();
    private readonly Dictionary<MilestoneDefinition, DeliveryOrder> orders = new();
    private readonly Dictionary<ItemDefinition, int> production = new();

    public TechnologyTier Tier { get; private set; }
    public event System.Action UnlocksChanged;
    public IReadOnlyList<MilestoneDefinition> Available => available;
    public MilestoneDefinition Selected { get; private set; }
    public MilestoneDefinition LastCompleted { get; private set; }
    public bool IsComplete(MilestoneDefinition goal) => completed.Contains(goal);
    public bool IsUnlocked(UnlockableDefinition entry) =>
        entry != null && (entry.UnlockMilestone == null ? entry.Tier <= Tier : IsComplete(entry.UnlockMilestone));

    public MilestoneProgress(ProgressionCatalog catalog)
    {
        this.catalog = catalog;
        foreach (var goal in catalog.Milestones)
        {
            foreach (var q in goal.Requirements)
                if (q.Type != MilestoneRequirementType.Delivery) production[q.Item] = 0;
            var costs = goal.Requirements.Where(q => q.Type == MilestoneRequirementType.Delivery)
                .Select(q => new ItemAmount(q.Item, q.Amount));
            if (goal.Requirements.Any(q => q.Type == MilestoneRequirementType.Delivery))
                orders.Add(goal, new DeliveryOrder(costs));
        }
        Refresh();
    }

    public bool Select(MilestoneDefinition goal)
    {
        if (!available.Contains(goal)) return false;
        Selected = goal;
        return true;
    }

    public int Count(MilestoneDefinition goal, MilestoneRequirement requirement) =>
        requirement.Type == MilestoneRequirementType.Delivery
            ? orders[goal].Delivered(requirement.Item) : production[requirement.Item];

    internal DeliveryOrder SelectedOrder => Selected != null && orders.TryGetValue(Selected, out var order) ? order : null;
    public bool RequiresDelivery => SelectedOrder != null;
    internal bool CanApprove => SelectedOrder?.CanApprove == true && ProductionMet(Selected);

    internal bool TryApprove(MilestoneDefinition goal)
    {
        if (goal == null || goal != Selected || !CanApprove || !SelectedOrder.TryApprove()) return false;
        Complete(goal);
        Refresh();
        return true;
    }

    // 실제 생산 완료 시 한 번만 기록한다. 이동, 창고 입출고, 납품은 포함하지 않는다.
    public void RecordProduction(ItemDefinition item, int amount)
    {
        if (item == null || amount <= 0 || !production.TryGetValue(item, out int count)) return;
        production[item] = (int)System.Math.Min(int.MaxValue, (long)count + amount);
        for (int i = 0; i < available.Count; i++)
        {
            var goal = available[i];
            if (!AutomaticCompletion(goal)) continue;
            Refresh();
            break;
        }
    }

    private bool AutomaticCompletion(MilestoneDefinition goal) => goal.UnlockedByDefault ||
        (goal.Requirements.Count > 0 && !orders.ContainsKey(goal) && ProductionMet(goal));

    private bool ProductionMet(MilestoneDefinition goal)
    {
        foreach (var q in goal.Requirements)
            if (q.Type != MilestoneRequirementType.Delivery && production[q.Item] < q.Amount) return false;
        return true;
    }

    private void Complete(MilestoneDefinition goal)
    {
        completed.Add(goal);
        if (goal.Tier > Tier) Tier = goal.Tier;
        if (!goal.UnlockedByDefault) LastCompleted = goal;
    }

    private void Refresh()
    {
        // 같은 티어의 독립 분기는 번호 순서가 아닌 선행 관계로 판정한다.
        bool changed;
        do
        {
            available.Clear();
            changed = false;
            foreach (var goal in catalog.Milestones)
            {
                if (IsComplete(goal) || (!goal.IsTierEntry && goal.Tier > Tier) ||
                    (goal.Parent != null && !IsComplete(goal.Parent)) ||
                    !goal.Prerequisites.All(IsComplete)) continue;

                if (AutomaticCompletion(goal))
                {
                    Complete(goal);
                    changed = true;
                }
                else available.Add(goal);
            }
        } while (changed);
        if (!available.Contains(Selected)) Selected = available.Count == 0 ? null : available[0];
        UnlocksChanged?.Invoke();
    }
}
