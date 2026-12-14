using System;
using UnityEngine;

// 배율은 이전 단계에 곱하지 않는 최종 값이다. 운송량과 안정화 레벨은 정수 단위다.
[Serializable]
public struct ResearchEffectData
{
    [SerializeField] private ResearchEffectType type;
    [SerializeField, Tooltip("기본 성능 대비 최종 배율(1.5 = 150%), 분당 운송량 또는 최대 안정화 레벨")]
    private float value;

    public ResearchEffectType Type => type;
    public float Value => value;
    public bool IsValid => float.IsFinite(value) && type switch
    {
        ResearchEffectType.ProductionSpeed or ResearchEffectType.ProductionYield => value > 0f,
        ResearchEffectType.TransportCapacity => value > 0f && value == Mathf.Floor(value),
        ResearchEffectType.StabilizationLevel => value >= 0f && value == Mathf.Floor(value),
        _ => false
    };

    public ResearchEffectData(ResearchEffectType type, float value)
    {
        this.type = type;
        this.value = value;
    }
}
