using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewProcessingRecipe", menuName = "Factory/Recipe Definition")]
public class ProcessingRecipeDefinition : UnlockableDefinition, ISerializationCallbackReceiver
{
    [Header("Recipe")]
    [SerializeField] private string recipeName;
    [SerializeField] private RecipeCategory category = RecipeCategory.Unassigned;
    [SerializeField] private ItemAmount[] inputs = Array.Empty<ItemAmount>();
    [SerializeField] private ItemAmount[] outputs = Array.Empty<ItemAmount>();
    [SerializeField, Min(0.01f), Tooltip("한 번 제작하는 데 필요한 초")] private float processingTime = 2f;
    [SerializeField, Tooltip("제작 설비의 기준 참조입니다. 해당 건물의 지원 제작법에도 등록하세요.")]
    private BuildingDefinition building;
    [SerializeField, Tooltip("생산품의 기본 제작법 여부. 건물의 초기 선택과는 별개입니다.")] private bool isDefault;

    protected override string CodePrefix => "RCP";
    public override string DisplayName => recipeName;
    public RecipeCategory Category => category;
    public IReadOnlyList<ItemAmount> Inputs => inputs;
    public IReadOnlyList<ItemAmount> Outputs => outputs;
    public float ProcessingTime => processingTime;
    public BuildingDefinition Building => building;
    public bool IsDefault => isDefault;

    // 현재 라인은 하나의 생산품만 처리한다. 복수 출력의 일부만 생산하지 않는다.
    public bool HasSingleOutput => outputs.Length == 1 && outputs[0].IsValid &&
        outputs[0].Amount <= outputs[0].Item.MaxStack && processingTime > 0f && float.IsFinite(processingTime);
    public ItemDefinition OutputItem => HasSingleOutput ? outputs[0].Item : null;
    public int OutputAmount => HasSingleOutput ? outputs[0].Amount : 0;
    public bool CanProcess
    {
        get
        {
            if (!HasSingleOutput || inputs.Length == 0) return false;
            for (int i = 0; i < inputs.Length; i++)
            {
                if (!inputs[i].IsValid || inputs[i].Amount > inputs[i].Item.MaxStack) return false;
                for (int j = 0; j < i; j++)
                    if (inputs[i].Item == inputs[j].Item) return false;
            }
            return true;
        }
    }

    public bool Produces(ItemDefinition item)
    {
        foreach (var product in outputs)
            if (product.Item == item && product.IsValid) return true;
        return false;
    }

    public override string GetValidationError()
    {
        string error = base.GetValidationError() ?? ItemAmount.Validate(inputs, "입력") ??
            ItemAmount.Validate(outputs, "출력");
        if (error != null) return error;
        if (processingTime <= 0f || !float.IsFinite(processingTime)) return "제작 시간은 양수여야 합니다.";
        if (outputs.Length == 0) return "생산품을 하나 이상 지정하세요.";
        if (inputs.Length == 0 && category != RecipeCategory.Mining) return "채굴 외의 제작법에는 재료가 필요합니다.";
        if (building == null) return "사용 건물을 지정하세요.";
        for (int i = 0; i < inputs.Length; i++)
            for (int j = 0; j < i; j++)
                if (inputs[i].Item == inputs[j].Item) return "같은 입력 아이템은 한 줄에 수량을 합쳐 입력하세요.";
        if (building is not ProductionBuildingDefinition && building is not ProcessingBuildingDefinition)
            return "자원 채취 또는 가공 건물을 지정하세요.";
        if (!building.SupportsRecipe(this)) return "사용 건물의 지원 제작법 목록에 이 제작법이 없습니다.";
        return null;
    }

    // 이전 에셋의 단일 항목은 로드 시 메모리에서만 변환한다. 저장을 강제하지 않는다.
    [SerializeField, HideInInspector] private ItemDefinition inputItem;
    [SerializeField, HideInInspector] private int inputAmount = 1;
    [SerializeField, HideInInspector] private ItemDefinition outputItem;
    [SerializeField, HideInInspector] private int outputAmount = 1;

    public void OnBeforeSerialize() { }

    public void OnAfterDeserialize()
    {
        // 직렬화 스레드에서는 Unity 객체의 == 연산자와 AssetDatabase를 호출하지 않는다.
        if (inputs.Length == 0 && !ReferenceEquals(inputItem, null))
            inputs = new[] { new ItemAmount(inputItem, inputAmount) };
        if (outputs.Length == 0 && !ReferenceEquals(outputItem, null))
            outputs = new[] { new ItemAmount(outputItem, outputAmount) };

        // 이후 사용자가 배열을 비워도 이전 항목이 다시 생기지 않게 한다.
        inputItem = outputItem = null;
    }
}
