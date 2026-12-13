using UnityEngine;

// ID와 요구 기술 티어만 공유하고, 분류는 각 정의의 전용 열거형으로 관리한다.
public abstract class FactoryDefinition : ScriptableObject
{
    [Header("Metadata")]
    // Unity는 m_ 접두사를 숨기므로 Inspector에서도 약어가 ID로 표시된다.
    [SerializeField] private string m_ID = string.Empty;
    // 기존 정수 필드의 이름과 번호를 유지해 저장된 티어를 그대로 읽는다.
    [SerializeField] private TechnologyTier tier = TechnologyTier.Tier0;

    public string ID => m_ID;
    public TechnologyTier Tier => tier;
}
