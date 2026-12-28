using TMPro;
using UnityEngine;

public sealed class ProductionDetailsUI : MonoBehaviour
{
    [SerializeField] private TMP_Text metric;
    [SerializeField] private TMP_Text metricCaption;
    [SerializeField] private TMP_Text tooltip;
    [SerializeField] private GameObject productionGroup;
    [SerializeField] private GameObject inputGroup;
    [SerializeField] private TMP_Text inputName;
    [SerializeField] private TMP_Text inputCount;
    [SerializeField] private TMP_Text outputName;
    [SerializeField] private TMP_Text outputCount;
    [SerializeField] private TMP_Text outputCaption;
    [SerializeField] private InventorySlotUI inputSlot;
    [SerializeField] private InventorySlotUI outputSlot;
    [SerializeField] private UnityEngine.UI.Image progress;
    [Header("Layout")]
    [SerializeField, Min(1f)] private float productionPanelHeight = 484f;
    [SerializeField, Min(1f)] private float metricUnitFontSize = 20f;
    [SerializeField] private RectTransform progressTrack;
    private Miner miner;
    private RecipeProcessor processor;
    private RecipeSelectionUI recipeSelection;
    private Vector2 productionPosition;
    private ProcessingRecipeDefinition displayedRecipe;
    private Conveyor conveyor;
    private RectTransform panel;
    private string defaultTooltip;
    private RectTransform outputCard;
    private Vector2 outputCardPosition, outputCardSize;
    private readonly System.Collections.Generic.List<InputCard> inputCards = new();
    private Vector2 trackPosition;

    // 프리팹의 입력 카드 모양을 유지하면서 제작법의 재료 수만큼 행을 늘린다.
    private sealed class InputCard
    {
        public RectTransform root;
        public TMP_Text caption, name, count;
        public InventorySlotUI slot;
    }

    private void Awake()
    {
        panel = (RectTransform)transform;
        recipeSelection = GetComponent<RecipeSelectionUI>();
        productionPosition = ((RectTransform)productionGroup.transform).anchoredPosition;
        outputCard = (RectTransform)outputSlot.transform.parent;
        outputCardPosition = outputCard.anchoredPosition;
        outputCardSize = outputCard.sizeDelta;
        trackPosition = progressTrack.anchoredPosition;
        inputCards.Add(new InputCard { root = (RectTransform)inputGroup.transform, name = inputName,
            count = inputCount, slot = inputSlot, caption = inputGroup.transform.Find("InputCaption").GetComponent<TMP_Text>() });
    }

    public void Bind(BuildingInstance building)
    {
        building.TryGetComponent(out miner);
        building.TryGetComponent(out processor);
        building.TryGetComponent(out conveyor);
        if (recipeSelection != null) recipeSelection.Bind(processor, building);
        UpdateLayout();
    }

    public bool IsPicking => recipeSelection != null && recipeSelection.IsPicking;
    public void ClosePicker() => recipeSelection.ClosePicker();

    // 창을 다시 열지 않아도 제작법과 활성 출력이 바뀌면 입력 카드와 진행 표시를 재배치한다.
    internal void UpdateLayout()
    {
        displayedRecipe = processor != null ? processor.Recipe : null;
        productionGroup.SetActive(miner != null || displayedRecipe != null || conveyor != null);
        float rows = recipeSelection != null ? recipeSelection.RowsHeight : 0f;
        ((RectTransform)productionGroup.transform).anchoredPosition = productionPosition + Vector2.down * rows;
        int count = processor != null ? processor.Inputs.Count : 0;
        float rowHeight = inputCards[0].root.sizeDelta.y + 12f;
        var first = inputCards[0].root.anchoredPosition;
        while (inputCards.Count < count)
        {
            var root = Instantiate(inputCards[0].root, productionGroup.transform);
            root.anchoredPosition = new Vector2(inputCards.Count % 2 == 0 ? first.x : outputCardPosition.x,
                first.y - inputCards.Count / 2 * rowHeight);
            inputCards.Add(new InputCard { root = root, name = root.Find("InputName").GetComponent<TMP_Text>(),
                count = root.Find("InputCount").GetComponent<TMP_Text>(), slot = root.GetComponentInChildren<InventorySlotUI>(true),
                caption = root.Find("InputCaption").GetComponent<TMP_Text>() });
        }
        for (int i = 0; i < inputCards.Count; i++) inputCards[i].root.gameObject.SetActive(i < count);
        // 재료가 여러 종류면 두 열로 배치하고, 완성품은 맨 아래 한 줄에 표시한다.
        float extraHeight = count > 1 ? (count + 1) / 2 * rowHeight : 0f;
        progressTrack.anchoredPosition = trackPosition + Vector2.down * extraHeight;
        outputCard.anchoredPosition = count > 1 ? first + Vector2.down * extraHeight : outputCardPosition;
        outputCard.sizeDelta = count > 1 ? new Vector2(progressTrack.rect.width, outputCardSize.y) : outputCardSize;
        float height = processor != null && displayedRecipe == null
            ? -productionPosition.y + rows + 56f : productionPanelHeight + extraHeight + rows;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        defaultTooltip = "건물 선택 해제  /  Esc 또는 빈 바닥 클릭";
        if (processor != null)
            defaultTooltip = displayedRecipe == null ? "제작법을 선택하면 재료를 받습니다." :
                processor.SlotCount > 1 ? "동시 생산 중 재료가 부족하면 낮은 번호부터 배정합니다." : "제작법을 바꾸면 진행 시간만 초기화됩니다.";
        tooltip.text = defaultTooltip;
    }

    public void Refresh()
    {
        if (processor != null && recipeSelection != null)
        {
            if (recipeSelection.IsPicking)
            {
                productionGroup.SetActive(false);
                if (panel.sizeDelta.y != recipeSelection.PickerHeight)
                {
                    panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, recipeSelection.PickerHeight);
                }
                return;
            }
            if (displayedRecipe != processor.Recipe) UpdateLayout();
            recipeSelection.RefreshSlots();
            if (processor.Recipe == null)
            {
                metricCaption.text = "입고 및 생산 중지";
                metric.text = "<size=34>제작법 미선택</size>";
                return;
            }
        }
        ItemDefinition outgoing = miner != null ? miner.OutputItem : processor != null && processor.Recipe != null ? processor.Recipe.OutputItem : conveyor != null ? conveyor.CurrentItem : null;
        if (processor != null && processor.Recipe != null)
        {
            for (int i = 0; i < processor.Inputs.Count; i++)
            {
                var need = processor.Recipe.Inputs[i];
                int stored = processor.Inputs[i].Amount;
                var card = inputCards[i];
                card.caption.text = $"입력  /  회당 {need.Amount}개";
                card.name.text = need.Item.ItemName;
                card.count.text = $"{stored:N0} / {need.Item.MaxStack:N0}";
                card.slot.SetItem(need.Item, stored);
            }
        }
        int outputAmount = miner != null ? miner.StoredAmount : processor != null ? processor.OutputAmount : conveyor != null ? conveyor.StoredAmount : 0;
        int outputMax = conveyor != null ? 1 : outgoing != null ? outgoing.MaxStack : 0;
        float rate = miner != null ? miner.MiningRate : processor != null ? processor.ProcessingRate : conveyor != null ? conveyor.TransportRate : 0;
        metric.text = $"{rate:0.##}<size={metricUnitFontSize}> 개 / 초</size>";
        metricCaption.text = miner != null ? "채굴 속도" : processor != null ? "생산 속도 / 출력 기준" : "운송 속도";
        if (processor != null && processor.SlotCount > 1)
            metricCaption.text = $"출력 {processor.ActiveSlot + 1}  /  생산 속도";
        outputName.text = NameOf(outgoing);
        outputCount.text = $"{outputAmount:N0} / {outputMax:N0}";
        outputCaption.text = miner != null ? "채굴 자원 / 출력 보관" : conveyor != null ? "운송 중인 아이템" : "출력 보관";
        if (processor != null && !processor.Definition.UsesOutputPorts)
        {
            outputCaption.text = "완성품 / 내부 보관";
            metricCaption.text = "제작 시간";
            metric.text = processor.Recipe != null ? $"{processor.Recipe.ProcessingTime:0.##}초" : "—";
        }
        outputSlot.SetItem(outgoing, outputAmount, outputMax);
        progress.fillAmount = processor != null ? processor.ProcessingProgress : conveyor != null ? conveyor.TransferProgress : miner != null ? miner.Progress : 0f;
        if (progressTrack != null)
            progress.rectTransform.sizeDelta = new Vector2(progressTrack.rect.width * progress.fillAmount, progressTrack.rect.height);
    }

    public void ShowSlotTooltip(string text) => tooltip.text = text ?? defaultTooltip;
    private static string NameOf(ItemDefinition item) => item != null ? item.ItemName : "없음";
}
