using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
public sealed class Miner : MonoBehaviour
{
    [SerializeField] private ItemBuffer outputBuffer = new();
    private BuildingInstance building;
    private ResourceNode node;
    private float elapsed;

    public ProcessingRecipeDefinition Recipe { get; private set; }
    public ItemDefinition OutputItem => Recipe != null ? Recipe.OutputItem : null;
    public int StoredAmount => outputBuffer.Amount;
    public int OutputCapacity => OutputItem != null ? OutputItem.MaxStack : 0;
    public float MiningRate => Recipe != null ? Recipe.OutputAmount / Recipe.ProcessingTime : 0f;
    public float Progress => Recipe != null ? Mathf.Clamp01(elapsed / Recipe.ProcessingTime) : 0f;

    // 같은 채굴기라도 설치된 노드에서 얻을 수 있는 아이템에 맞춰 제작법을 고른다.
    internal void InitializeProduction(BuildingInstance instance, ProductionBuildingDefinition definition)
    {
        building = instance;
        node = instance.ResourceNode;
        Recipe = null;
        if (node == null || node.Definition == null) return;

        foreach (var candidate in definition.SupportedRecipes)
        {
            if (candidate == null || candidate.Category != RecipeCategory.Mining || candidate.Inputs.Count != 0 ||
                !candidate.HasSingleOutput || candidate.OutputItem != node.Definition.ExtractedItem ||
                !instance.GridSystem.IsUnlocked(candidate)) continue;
            Recipe = candidate;
            break;
        }
        if (Recipe == null) Debug.LogWarning("이 자원 노드를 지원하는 채굴 제작법이 없습니다.", this);
    }

    private void Update()
    {
        if (building == null || Recipe == null) return;
        building.TryPushOne(outputBuffer);
        if (node == null || !node.HasResources || !outputBuffer.CanAdd(OutputItem, Recipe.OutputAmount)) return;

        elapsed += Time.deltaTime;
        while (elapsed >= Recipe.ProcessingTime && outputBuffer.CanAdd(OutputItem, Recipe.OutputAmount))
        {
            if (!node.TryExtract(Recipe.OutputAmount)) break;
            int produced = outputBuffer.Add(OutputItem, Recipe.OutputAmount);
            building.GridSystem.Progress?.RecordProduction(OutputItem, produced);
            elapsed -= Recipe.ProcessingTime;
        }
    }
}
