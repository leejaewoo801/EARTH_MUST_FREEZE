using System;
using System.Collections.Generic;
using UnityEngine;

// 단계마다 요구 티어와 세부 마일스톤을 독립적으로 지정한다.
[Serializable]
public sealed class ResearchLevelData
{
    [SerializeField, Min(0)] private int level;
    [SerializeField] private TechnologyTier tier;
    [SerializeField] private MilestoneDefinition unlockMilestone;
    [SerializeField] private ItemAmount[] requirements = Array.Empty<ItemAmount>();
    [SerializeField] private ResearchEffectData[] effects = Array.Empty<ResearchEffectData>();

    public int Level => level;
    public TechnologyTier Tier => tier;
    public MilestoneDefinition UnlockMilestone => unlockMilestone;
    public IReadOnlyList<ItemAmount> Requirements => requirements;
    public IReadOnlyList<ResearchEffectData> Effects => effects;

    public string GetValidationError()
    {
        if (unlockMilestone != null && unlockMilestone.Tier != tier) return "해금 마일스톤의 티어와 다릅니다.";
        var types = new HashSet<ResearchEffectType>();
        foreach (var effect in effects)
        {
            if (!effect.IsValid) return "효과의 값과 단위를 확인하세요.";
            if (!types.Add(effect.Type)) return "같은 종류의 효과가 중복됩니다.";
        }
        return ItemAmount.Validate(requirements, "연구 재료");
    }
}
