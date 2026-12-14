using UnityEngine;

// 게임 코드와 CraftPlan 편집기의 UUID는 서로 다른 식별자다.
public abstract class FactoryDefinition : ScriptableObject
{
    [Header("Metadata")]
    [SerializeField, Tooltip("게임에서 사용하는 코드. 예: ITM-0001")] private string m_ID = string.Empty;
    [SerializeField, Tooltip("선택 사항. CraftPlan의 내부 id이며 Unity GUID와 다릅니다.")] private string craftPlanUuid;
    [SerializeField, TextArea(2, 5)] private string description;

    public string ID => m_ID;
    public string CraftPlanUuid => craftPlanUuid;
    public string Description => description;
    // 기존 itemName, buildingName의 직렬화 경로를 그대로 사용한다.
    public abstract string DisplayName { get; }
    protected abstract string CodePrefix { get; }

    // 비어 있는 새 에셋도 편집할 수 있도록 값을 교정하거나 예외를 던지지 않는다.
    public virtual string GetValidationError()
    {
        if (CodePrefix != null && !string.IsNullOrEmpty(m_ID) &&
            !System.Text.RegularExpressions.Regex.IsMatch(m_ID, "^" + CodePrefix + @"-[0-9]{4}\z"))
            return $"ID는 {CodePrefix}-0001 형식이어야 합니다.";
        if (!string.IsNullOrEmpty(craftPlanUuid) && !System.Guid.TryParse(craftPlanUuid, out _))
            return "CraftPlan UUID 형식을 확인하세요.";
        return null;
    }
}
