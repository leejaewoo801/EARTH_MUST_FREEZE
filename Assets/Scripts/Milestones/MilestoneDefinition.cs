using System;
using System.Collections.Generic;
using UnityEngine;

// 완료 조건만 정의한다. 누적 생산량과 실제 납품량은 에셋에 기록하지 않는다.
[Serializable]
public sealed class MilestoneRequirement
{
    [SerializeField] private MilestoneRequirementType type;
    [SerializeField] private ItemDefinition item;
    [SerializeField, Min(1), Tooltip("최초 생산은 수량과 관계없이 1개로 취급합니다.")] private int amount = 1;

    public MilestoneRequirementType Type => type;
    public ItemDefinition Item => item;
    public int Amount => type == MilestoneRequirementType.FirstProduction ? 1 : amount;
}

[CreateAssetMenu(fileName = "NewMilestone", menuName = "Factory/Milestone Definition")]
public sealed class MilestoneDefinition : FactoryDefinition
{
    [Header("Milestone")]
    [SerializeField] private string milestoneName;
    [SerializeField] private TechnologyTier tier;
    [SerializeField, Min(0)] private int subTier;
    [SerializeField] private bool isTierEntry;
    [SerializeField] private bool unlockedByDefault;
    [SerializeField] private MilestoneDefinition parent;
    [SerializeField] private MilestoneDefinition[] prerequisites = Array.Empty<MilestoneDefinition>();
    [SerializeField] private MilestoneRequirement[] requirements = Array.Empty<MilestoneRequirement>();

    // 정식 ID 규칙이 없어 접두사를 검사하지 않는다.
    protected override string CodePrefix => null;
    public override string DisplayName => milestoneName;
    public TechnologyTier Tier => tier;
    public int SubTier => subTier;
    public bool IsTierEntry => isTierEntry;
    public bool UnlockedByDefault => unlockedByDefault;
    public MilestoneDefinition Parent => parent;
    public IReadOnlyList<MilestoneDefinition> Prerequisites => prerequisites;
    public IReadOnlyList<MilestoneRequirement> Requirements => requirements;

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null) return error;
        if (parent == this || Array.IndexOf(prerequisites, this) >= 0)
            return "자기 자신을 상위 또는 선행 마일스톤으로 지정할 수 없습니다.";
        if (subTier < 0) return "세부 마일스톤 순서는 음수일 수 없습니다.";
        foreach (var prerequisite in prerequisites)
            if (prerequisite == null) return "비어 있는 선행 마일스톤이 있습니다.";
        foreach (var requirement in requirements)
            if (requirement == null || requirement.Item == null || requirement.Amount < 1)
                return "완료 조건에 아이템과 올바른 수량을 지정하세요.";
        return null;
    }
}
