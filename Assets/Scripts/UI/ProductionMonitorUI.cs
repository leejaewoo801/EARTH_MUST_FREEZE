using System.Text;
using TMPro;
using UnityEngine;

public class ProductionMonitorUI : MonoBehaviour
{
    [SerializeField]
    private TMP_Text statusText;

    [SerializeField]
    private float refreshInterval = 0.1f;


    private float refreshTimer;

    private readonly StringBuilder builder =
        new();


    private void Update()
    {
        refreshTimer +=
            Time.unscaledDeltaTime;

        if (refreshTimer <
            refreshInterval)
        {
            return;
        }

        refreshTimer = 0f;

        RefreshUI();
    }


    private void RefreshUI()
    {
        builder.Clear();

        builder.AppendLine(
            "<b>생산 상태</b>");

        builder.AppendLine();

        int extractorIndex = 1;
        int smelterIndex = 1;
        int storageIndex = 1;

        foreach (
            BuildingInstance building
            in BuildingInstance.ActiveInstances)
        {
            if (building == null ||
                !building.IsInitialized)
            {
                continue;
            }

            Extractor extractor =
                building
                    .GetComponent<Extractor>();

            if (extractor != null)
            {
                AppendExtractor(
                    extractor,
                    extractorIndex++);

                continue;
            }

            Smelter smelter =
                building
                    .GetComponent<Smelter>();

            if (smelter != null)
            {
                AppendSmelter(
                    smelter,
                    smelterIndex++);

                continue;
            }

            Storage storage =
                building
                    .GetComponent<Storage>();

            if (storage != null)
            {
                AppendStorage(
                    storage,
                    storageIndex++);
            }
        }

        statusText.text =
            builder.ToString();
    }


    private void AppendExtractor(
        Extractor extractor,
        int index)
    {
        string itemName =
            GetItemName(
                extractor.OutputItem);

        builder.AppendLine(
            $"<b>채굴기 #{index}</b>");

        builder.AppendLine(
            $"  {itemName}: " +
            $"{extractor.StoredAmount}/" +
            $"{extractor.OutputCapacity}");

        builder.AppendLine();
    }


    private void AppendSmelter(
        Smelter smelter,
        int index)
    {
        builder.AppendLine(
            $"<b>재련기 #{index}</b>");

        if (smelter.Recipe == null)
        {
            builder.AppendLine(
                "  Recipe 없음");

            builder.AppendLine();

            return;
        }

        string inputName =
            GetItemName(
                smelter.Recipe.InputItem);

        string outputName =
            GetItemName(
                smelter.Recipe.OutputItem);

        builder.AppendLine(
            $"  입력: {inputName} " +
            $"{smelter.InputAmount}/" +
            $"{smelter.InputCapacity}");

        builder.AppendLine(
            $"  재련: " +
            $"{smelter.ProcessingProgress * 100f:0}%");

        builder.AppendLine(
            $"  출력: {outputName} " +
            $"{smelter.OutputAmount}/" +
            $"{smelter.OutputCapacity}");

        builder.AppendLine();
    }


    private void AppendStorage(
        Storage storage,
        int index)
    {
        string itemName =
            GetItemName(
                storage.StoredItem);

        builder.AppendLine(
            $"<b>저장소 #{index}</b>");

        builder.AppendLine(
            $"  {itemName}: " +
            $"{storage.StoredAmount}/" +
            $"{storage.Capacity}");

        builder.AppendLine();
    }


    private string GetItemName(
        ItemDefinition item)
    {
        return item == null
            ? "Empty"
            : item.ItemName;
    }
}