using UnityEngine;

[CreateAssetMenu(
    fileName = "NewProcessingRecipe",
    menuName = "Factory/Processing Recipe")]

// 재련법 데이터
public class ProcessingRecipeDefinition : ScriptableObject
{
    [SerializeField] private ItemDefinition inputItem;
    [SerializeField, Min(1)] private int inputAmount = 1;
    [SerializeField] private ItemDefinition outputItem;
    [SerializeField, Min(1)] private int outputAmount = 1;
    [SerializeField, Min(0.01f)] private float processingTime = 2f;

    public ItemDefinition InputItem => inputItem;
    public int InputAmount => inputAmount;
    public ItemDefinition OutputItem => outputItem;
    public int OutputAmount => outputAmount;
    public float ProcessingTime => processingTime;
}
