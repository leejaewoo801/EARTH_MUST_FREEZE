using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewProcessingBuilding", menuName = "Factory/Buildings/Processing Building", order = 1)]
public sealed class ProcessingBuildingDefinition : InputOutputBuildingDefinition
{
    [SerializeField] private ProcessingRecipeDefinition[] supportedRecipes = System.Array.Empty<ProcessingRecipeDefinition>();
    [SerializeField, Tooltip("목록에서 우선 표시할 제작법입니다. 설치 후 플레이어가 직접 선택해야 가동합니다.")]
    private ProcessingRecipeDefinition recipe;
    [SerializeField, Tooltip("출력 포트 없이 완성품을 설비 내부에 보관합니다.")]
    private bool storeOutputInternally;
    [SerializeField, Tooltip("출력 포트별로 제작법을 지정하고 동시에 생산합니다. 재료 요청이 겹치면 낮은 번호가 우선입니다.")]
    private bool recipePerOutput;

    public override BuildingKind Kind => BuildingKind.Processing;
    public override IReadOnlyList<ProcessingRecipeDefinition> SupportedRecipes => supportedRecipes;
    public ProcessingRecipeDefinition DefaultRecipe => recipe;
    public override bool UsesOutputPorts => !storeOutputInternally;
    public bool RecipePerOutput => UsesOutputPorts && recipePerOutput;

    protected override string GetPortCountError()
    {
        if (InputPorts.Count == 0) return "가공 건물은 입력이 하나 이상 필요합니다.";
        return UsesOutputPorts && OutputPorts.Count == 0 ? "출력 포트를 추가하거나 내부 보관을 선택하세요." : null;
    }

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null || recipe == null) return error;
        if (!SupportsRecipe(recipe))
            return "기본 제작법의 사용 건물과 지원 목록을 확인하세요.";
        return null;
    }
}
