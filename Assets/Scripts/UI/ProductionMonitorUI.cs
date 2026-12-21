using System.Text;
using TMPro;
using UnityEngine;

// 현재 라인의 실제 건물 이름과 모든 투입·산출 수량을 표시한다.
public class ProductionMonitorUI : MonoBehaviour
{
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private float refreshInterval = 0.1f;
    private float refreshTimer;
    private readonly StringBuilder builder = new();

    private void Update()
    {
        refreshTimer += Time.unscaledDeltaTime;
        if (refreshTimer < refreshInterval) return;
        refreshTimer = 0f;
        RefreshUI();
    }

    private void RefreshUI()
    {
        builder.Clear();
        builder.AppendLine("<b>생산 현황</b>");
        foreach (var building in BuildingInstance.ActiveInstances)
        {
            if (building == null || !building.IsInitialized || building.TryGetComponent<Conveyor>(out _)) continue;
            builder.AppendLine($"<b>{building.Definition.BuildingName} ({building.Origin.x}, {building.Origin.z})</b>");
            if (building.TryGetComponent(out Miner miner))
                builder.AppendLine($"  {miner.OutputItem?.ItemName} {miner.StoredAmount}/{miner.OutputCapacity}");
            else if (building.TryGetComponent(out RecipeProcessor processor))
            {
                if (processor.Recipe == null)
                {
                    builder.AppendLine("  제작법 미선택");
                    continue;
                }
                for (int i = 0; i < processor.Inputs.Count; i++)
                {
                    var input = processor.Recipe.Inputs[i];
                    builder.AppendLine($"  입력  {input.Item.ItemName} {processor.Inputs[i].Amount}/{input.Item.MaxStack}");
                }
                for (int i = 0; i < processor.SlotCount; i++)
                {
                    var recipe = processor.GetRecipe(i);
                    if (recipe == null) continue;
                    string label = building.HasOutput ? $"출력 {i + 1}" : "내부 보관";
                    builder.AppendLine($"  {label}  {recipe.OutputItem.ItemName} {processor.GetOutput(i).Amount}/{recipe.OutputItem.MaxStack}  진행 {processor.GetProgress(i):P0}");
                }
            }
            else if (building.TryGetComponent(out ItemContainer container))
                builder.AppendLine($"  보관  {container.StoredAmount}개  ({container.UsedSlotCount}/{container.SlotCount}칸)");
        }
        statusText.text = builder.ToString();
    }
}
