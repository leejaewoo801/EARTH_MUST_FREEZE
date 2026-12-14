using UnityEngine;

// 한 번 해금되는 정의에만 적용한다. 연구는 각 레벨에서 별도로 조건을 가진다.
public abstract class UnlockableDefinition : FactoryDefinition
{
    [SerializeField] private TechnologyTier tier = TechnologyTier.Tier0;
    [SerializeField, Tooltip("세부 해금 시점. CraftPlan의 unlockTierId가 가리키는 마일스톤입니다.")]
    private MilestoneDefinition unlockMilestone;

    public TechnologyTier Tier => tier;
    public MilestoneDefinition UnlockMilestone => unlockMilestone;

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null) return error;
        return unlockMilestone != null && unlockMilestone.Tier != tier
            ? "요구 티어가 해금 마일스톤의 티어와 다릅니다." : null;
    }
}
