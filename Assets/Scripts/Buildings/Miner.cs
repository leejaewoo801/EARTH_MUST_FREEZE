using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
public sealed class Miner : MonoBehaviour
{
    [SerializeField] private ItemBuffer outputBuffer = new();
    private MiningState state;
    public ProcessingRecipeDefinition Recipe => state?.Recipe;
    public ItemDefinition OutputItem => Recipe?.OutputItem;
    public int StoredAmount => outputBuffer.Amount;
    public int OutputCapacity => OutputItem != null ? OutputItem.MaxStack : 0;
    public float MiningRate => Recipe != null ? Recipe.OutputAmount / Recipe.ProcessingTime : 0f;
    public float Progress => state?.Progress ?? 0;

    internal void Bind(BuildingState building, ResourceState node, bool restoring = false)
    {
        state = building.Mining ??= new MiningState(outputBuffer);
        outputBuffer = state.Output;
        if (!restoring) state.InitializeProduction(building, node);
    }
}

// 채굴 대상은 이동 시 바뀌어도 출력 버퍼와 남은 시간은 유지한다.
internal sealed class MiningState
{
    internal readonly ItemBuffer Output;
    internal MiningState(ItemBuffer output) => Output = output;
    private ResourceState node;
    private float elapsed;
    public ProcessingRecipeDefinition Recipe { get; private set; }
    public ItemDefinition OutputItem => Recipe != null ? Recipe.OutputItem : null;
    public float Progress => Recipe != null ? Mathf.Clamp01(elapsed / Recipe.ProcessingTime) : 0f;

    // 같은 채굴기라도 설치된 노드에서 얻을 수 있는 아이템에 맞춰 제작법을 고른다.
    internal void InitializeProduction(BuildingState instance, ResourceState resource)
    {
        var definition = (ProductionBuildingDefinition)instance.Definition;
        node = resource;
        Recipe = null;
        if (node == null || node.Definition == null) return;

        foreach (var candidate in definition.SupportedRecipes)
        {
            if (candidate == null || candidate.Category != RecipeCategory.Mining || candidate.Inputs.Count != 0 ||
                !candidate.HasSingleOutput || candidate.OutputItem != node.Definition.ExtractedItem ||
                instance.Region.Progress?.IsUnlocked(candidate) == false) continue;
            Recipe = candidate;
            break;
        }
        if (Recipe == null) Debug.LogWarning("이 자원 노드를 지원하는 채굴 제작법이 없습니다.");
    }

    internal void Tick(BuildingState building, float deltaTime)
    {
        if (building == null || Recipe == null) return;
        building.TryPushOne(Output);
        if (node == null || !node.HasResources || !Output.CanAdd(OutputItem, Recipe.OutputAmount)) return;

        elapsed += deltaTime;
        while (elapsed >= Recipe.ProcessingTime && Output.CanAdd(OutputItem, Recipe.OutputAmount))
        {
            if (!node.TryExtract(Recipe.OutputAmount)) break;
            int produced = Output.Add(OutputItem, Recipe.OutputAmount);
            building.Region.Progress?.RecordProduction(OutputItem, produced);
            elapsed -= Recipe.ProcessingTime;
        }
    }
}
