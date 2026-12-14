using System;
using System.Collections.Generic;
using UnityEngine;

// 마일스톤과 연구의 표시 순서를 한 곳에서 관리한다. 플레이어 진행 상태는 저장하지 않는다.
[CreateAssetMenu(fileName = "ProgressionCatalog", menuName = "Factory/Progression Catalog")]
public sealed class ProgressionCatalog : ScriptableObject
{
    // 아직 제작되지 않은 콘텐츠도 메뉴에 표시한다. 실제 건설 가능 여부와는 별개다.
    [Serializable]
    public sealed class UnlockList
    {
        [SerializeField] private MilestoneDefinition milestone;
        [SerializeField] private string[] items;
        [SerializeField] private string[] buildings;
        [SerializeField] private string[] recipes;

        public MilestoneDefinition Milestone => milestone;
        public IReadOnlyList<string> Items => items;
        public IReadOnlyList<string> Buildings => buildings;
        public IReadOnlyList<string> Recipes => recipes;
    }

    [SerializeField] private string initialTierName;
    [SerializeField] private ResearchBuildingDefinition milestoneFacility;
    [SerializeField] private MilestoneDefinition[] milestones = Array.Empty<MilestoneDefinition>();
    [SerializeField] private ResearchDefinition[] research = Array.Empty<ResearchDefinition>();
    [SerializeField] private UnlockList[] unlocks = Array.Empty<UnlockList>();

    public ResearchBuildingDefinition MilestoneFacility => milestoneFacility;
    public IReadOnlyList<MilestoneDefinition> Milestones => milestones;
    public IReadOnlyList<ResearchDefinition> Research => research;

    public UnlockList GetUnlocks(MilestoneDefinition milestone)
    {
        foreach (var list in unlocks)
            if (list.Milestone == milestone) return list;
        return null;
    }

    public string GetTierName(TechnologyTier tier)
    {
        if (tier == TechnologyTier.Tier0) return initialTierName;
        foreach (var milestone in milestones)
            if (milestone != null && milestone.Tier == tier && milestone.IsTierEntry)
                return milestone.DisplayName;
        return string.Empty;
    }

    public IEnumerable<MilestoneDefinition> GetMilestones(TechnologyTier tier)
    {
        foreach (var milestone in milestones)
            if (milestone != null && milestone.Tier == tier)
                yield return milestone;
    }
}
