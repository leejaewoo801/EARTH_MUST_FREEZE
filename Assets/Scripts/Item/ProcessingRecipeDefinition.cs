using UnityEngine;

[CreateAssetMenu(
    fileName = "NewProcessingRecipe",
    menuName = "Factory/Processing Recipe")]

// 재련법 데이터
public class ProcessingRecipeDefinition : FactoryDefinition
{
    // 제작 공정 분류는 투입·산출 아이템의 분류와 독립적으로 설정한다.
    [SerializeField] private RecipeCategory category = RecipeCategory.Unassigned;
    public RecipeCategory Category => category;

    [Header("Recipe")]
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
