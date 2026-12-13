using UnityEngine;

[CreateAssetMenu(fileName = "NewProcessingBuilding", menuName = "Buildings/Processing Building", order = 1)]
public sealed class ProcessingBuildingDefinition : InputOutputBuildingDefinition
{
    // 기존 컨베이어는 입출력 정의만 재사용하고 레시피 없이 운송한다.
    [SerializeField] private ProcessingRecipeDefinition recipe;
    public ProcessingRecipeDefinition Recipe => recipe;
}
