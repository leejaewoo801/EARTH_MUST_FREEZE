using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(BuildingSelectionOutline))]
public sealed class BuildingDetailsUI : MonoBehaviour
{
    [SerializeField] private BuildingPlacementManager placementManager;
    [SerializeField] private GridMouseSelector mouseSelector;
    [SerializeField] private Material outlineMaterial;
    [SerializeField] private RectTransform panel;
    [SerializeField] private AssemblyDetailsUI assemblyPanel;
    [SerializeField] private CargoNodeDetailsUI cargoDetails;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text subtitle;
    [SerializeField] private TMP_Text metric;
    [SerializeField] private TMP_Text metricCaption;
    [SerializeField] private TMP_Text ports;
    [SerializeField] private TMP_Text tooltip;
    [SerializeField] private GameObject productionGroup;
    [SerializeField] private GameObject storageGroup;
    [SerializeField] private GameObject inputGroup;
    [SerializeField] private TMP_Text inputName;
    [SerializeField] private TMP_Text inputCount;
    [SerializeField] private TMP_Text outputName;
    [SerializeField] private TMP_Text outputCount;
    [SerializeField] private TMP_Text outputCaption;
    [SerializeField] private InventorySlotUI inputSlot;
    [SerializeField] private InventorySlotUI outputSlot;
    [SerializeField] private InventorySlotUI[] storageSlots;
    [SerializeField] private UnityEngine.UI.Image progress;
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [Header("Layout")]
    [SerializeField, Min(1f)] private float productionPanelHeight = 484f;
    [SerializeField, Min(1f)] private float metricUnitFontSize = 20f;
    [SerializeField] private RectTransform progressTrack;
    [SerializeField] private UnityEvent selectionChanged = new();
    private BuildingSelectionOutline outline;
    private BuildingCatalog catalog;
    private Miner miner;
    private RecipeProcessor processor;
    private RecipeSelectionUI recipeSelection;
    private Vector2 productionPosition;
    private ProcessingRecipeDefinition displayedRecipe;
    private ItemContainer storage;
    private Conveyor conveyor;
    private CargoNode cargo;
    private float refreshTimer;
    private string defaultTooltip;
    private DraggableUIPanel dragHandle;
    private Vector2 inventoryPanelSize;
    private UnityEngine.UI.GridLayoutGroup inventoryLayout;
    private Vector2 initialPanelPosition;
    private int storagePage;
    private RectTransform outputCard;
    private Vector2 outputCardPosition, outputCardSize, outputNameSize, outputCaptionSize;
    private readonly System.Collections.Generic.List<InputCard> inputCards = new();
    private Vector2 trackPosition;

    // 프리팹의 입력 카드 모양을 유지하면서 제작법의 재료 수만큼 행을 늘린다.
    private sealed class InputCard
    {
        public RectTransform root;
        public TMP_Text caption, name, count;
        public InventorySlotUI slot;
    }

    public BuildingInstance SelectedBuilding { get; private set; }
    private bool ShowingAssembly => assemblyPanel != null && assemblyPanel.gameObject.activeSelf;
    public bool IsOpen => ShowingAssembly || (panel != null && panel.gameObject.activeSelf);
    public InventorySlotUI[] StorageSlots => storageSlots;

    private void Awake()
    {
        outline = GetComponent<BuildingSelectionOutline>();
        recipeSelection = GetComponent<RecipeSelectionUI>();
        productionPosition = ((RectTransform)productionGroup.transform).anchoredPosition;
        // 같은 프리팹을 쓰는 다른 정의도 건물 목록에서 지정한 이름으로 구분한다.
        var catalogUI = FindFirstObjectByType<BuildingCatalogUI>();
        if (catalogUI != null) catalog = catalogUI.Catalog;
        // Scene references cannot be stored in a prefab. Explicit scene overrides take priority.
        if (placementManager == null) placementManager = FindFirstObjectByType<BuildingPlacementManager>();
        if (mouseSelector == null) mouseSelector = FindFirstObjectByType<GridMouseSelector>();
        dragHandle = panel.GetComponentInChildren<DraggableUIPanel>(true);
        inventoryPanelSize = panel.sizeDelta;
        inventoryLayout = storageGroup.GetComponent<UnityEngine.UI.GridLayoutGroup>();
        initialPanelPosition = panel.anchoredPosition;
        outputCard = (RectTransform)outputSlot.transform.parent;
        outputCardPosition = outputCard.anchoredPosition;
        outputCardSize = outputCard.sizeDelta;
        outputNameSize = outputName.rectTransform.sizeDelta;
        outputCaptionSize = outputCaption.rectTransform.sizeDelta;
        trackPosition = progressTrack.anchoredPosition;
        inputCards.Add(new InputCard { root = (RectTransform)inputGroup.transform, name = inputName,
            count = inputCount, slot = inputSlot, caption = inputGroup.transform.Find("InputCaption").GetComponent<TMP_Text>() });
        if (closeButton != null) closeButton.onClick.AddListener(ClearSelection);
        panel.gameObject.SetActive(false);
        if (assemblyPanel != null) assemblyPanel.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (placementManager != null && placementManager.UIBlocksInput) return;
        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (escape && cargo != null && cargoDetails.IsPicking)
        {
            cargoDetails.ClosePicker();
            return;
        }
        if (escape && IsOpen && recipeSelection != null && recipeSelection.IsPicking)
        {
            recipeSelection.ClosePicker();
            return;
        }
        if ((placementManager != null && (placementManager.IsPlacementMode || placementManager.CompletedPipeThisFrame)) || escape)
        {
            if (IsOpen) ClearSelection();
            return;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
            (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
        {
            if (mouseSelector != null && mouseSelector.TryGetMouseBuilding(out BuildingInstance building)) SelectBuilding(building);
            else ClearSelection();
        }
        if (!IsOpen) return;
        if (SelectedBuilding == null || !SelectedBuilding.isActiveAndEnabled || !SelectedBuilding.IsInitialized)
        {
            ClearSelection();
            return;
        }
        // 기존 10×3 프리팹을 재사용해 더 큰 창고도 페이지 단위로 확인한다.
        if (storage != null && storage.SlotCount > storageSlots.Length && Keyboard.current != null)
        {
            if (Keyboard.current.pageDownKey.wasPressedThisFrame) ChangeStoragePage(1);
            if (Keyboard.current.pageUpKey.wasPressedThisFrame) ChangeStoragePage(-1);
        }
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f) { RefreshView(); refreshTimer = 0.1f; }
    }

    public void SelectBuilding(BuildingInstance building)
    {
        if (building == null || !building.IsInitialized) { ClearSelection(); return; }
        if (SelectedBuilding == building) return;
        var position = ShowingAssembly ? assemblyPanel.Position : IsOpen ? panel.anchoredPosition : initialPanelPosition;
        SelectedBuilding = building;
        storagePage = 0;
        building.TryGetComponent(out miner);
        building.TryGetComponent(out processor);
        building.TryGetComponent(out storage);
        building.TryGetComponent(out conveyor);
        building.TryGetComponent(out cargo);
        if (cargoDetails != null) cargoDetails.Bind(cargo);
        bool assembly = assemblyPanel != null && AssemblyDetailsUI.Supports(processor);
        panel.gameObject.SetActive(!assembly);
        if (assemblyPanel != null) assemblyPanel.gameObject.SetActive(assembly);
        if (recipeSelection != null) recipeSelection.Bind(assembly ? null : processor, building);
        outline.Show(building, outlineMaterial);
        string displayName = catalog != null ? catalog.DisplayName(building.Definition) : building.Definition.BuildingName;
        if (assembly)
        {
            assemblyPanel.Bind(processor, displayName, position, outline);
            selectionChanged.Invoke();
            return;
        }
        panel.anchoredPosition = position;
        storageGroup.SetActive(storage != null);
        UpdateLayout();
        title.text = displayName;
        subtitle.text = $"시설 정보   /   {building.Origin.x:00}, {building.Origin.z:00}";
        string input = building.HasInput ? "입력  " + PortLabel(building.InputPortCount, building.InputDirection) : "";
        string output = building.HasOutput ? "출력  " + PortLabel(building.OutputPortCount, building.OutputDirection) : "";
        ports.text = building.HasInput && building.HasOutput ? $"{input}     →     {output}" : input + output;
        RefreshView();
        selectionChanged.Invoke();
    }

    // 창을 다시 열지 않아도 제작법과 활성 출력이 바뀌면 입력 카드와 진행 표시를 재배치한다.
    internal void UpdateLayout()
    {
        displayedRecipe = processor != null ? processor.Recipe : null;
        productionGroup.SetActive(miner != null || displayedRecipe != null || conveyor != null);
        float rows = recipeSelection != null ? recipeSelection.RowsHeight : 0f;
        ((RectTransform)productionGroup.transform).anchoredPosition = productionPosition + Vector2.down * rows;
        int inputRows = processor != null ? processor.Inputs.Count : 0;
        float rowHeight = inputCards[0].root.sizeDelta.y + 12f;
        while (inputCards.Count < inputRows)
        {
            var root = Instantiate(inputCards[0].root, productionGroup.transform);
            root.anchoredPosition = inputCards[0].root.anchoredPosition + Vector2.down * (inputCards.Count * rowHeight);
            inputCards.Add(new InputCard { root = root, name = root.Find("InputName").GetComponent<TMP_Text>(),
                count = root.Find("InputCount").GetComponent<TMP_Text>(), slot = root.GetComponentInChildren<InventorySlotUI>(true),
                caption = root.Find("InputCaption").GetComponent<TMP_Text>() });
        }
        for (int i = 0; i < inputCards.Count; i++) inputCards[i].root.gameObject.SetActive(i < inputRows);
        float extraHeight = Mathf.Max(0, inputRows - 1) * rowHeight;
        progressTrack.anchoredPosition = trackPosition + Vector2.down * extraHeight;
        float singleWidth = ((RectTransform)productionGroup.transform).rect.width;
        outputCard.anchoredPosition = processor != null ? outputCardPosition : ((RectTransform)inputGroup.transform).anchoredPosition;
        outputCard.sizeDelta = processor != null ? outputCardSize : new Vector2(singleWidth, outputCardSize.y);
        float extraWidth = processor != null ? 0 : singleWidth - outputCardSize.x;
        outputName.rectTransform.sizeDelta = outputNameSize + new Vector2(extraWidth, 0);
        outputCaption.rectTransform.sizeDelta = outputCaptionSize + new Vector2(extraWidth, 0);
        float height = processor != null && displayedRecipe == null
            ? -productionPosition.y + rows + 56f : productionPanelHeight + extraHeight + rows;
        panel.sizeDelta = storage != null ? GetContainerPanelSize() : new Vector2(inventoryPanelSize.x, height);
        if (dragHandle != null) dragHandle.ClampToParent();
        defaultTooltip = storage != null ? "칸에 마우스를 올리면 아이템과 최대 스택을 확인합니다." : "건물 선택 해제  /  Esc 또는 빈 바닥 클릭";
        if (processor != null)
            defaultTooltip = displayedRecipe == null ? "제작법을 선택하면 재료를 받습니다." :
                processor.SlotCount > 1 ? "동시 생산 중 재료가 부족하면 낮은 번호부터 배정합니다." : "제작법을 바꾸면 진행 시간만 초기화됩니다.";
        if (storage != null && storage.SlotCount > storageSlots.Length)
            defaultTooltip = "PgUp / PgDn   이전 / 다음 페이지";
        tooltip.text = defaultTooltip;
    }

    private static string PortLabel(int count, GridDirection side) =>
        count == 1 ? DirectionName(side) : $"{count}개";

    // 작은 컨테이너는 현재 보이는 행만큼만 공간을 차지한다. 큰 시설의 페이지 수는 그대로 유지한다.
    private Vector2 GetContainerPanelSize()
    {
        if (inventoryLayout == null || inventoryLayout.constraint != UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount)
            return inventoryPanelSize;
        int columns = Mathf.Max(1, inventoryLayout.constraintCount);
        int rows = (storageSlots.Length + columns - 1) / columns;
        int visibleRows = Mathf.Clamp((storage.SlotCount + columns - 1) / columns, 1, rows);
        float rowHeight = inventoryLayout.cellSize.y + inventoryLayout.spacing.y;
        return inventoryPanelSize - Vector2.up * ((rows - visibleRows) * rowHeight);
    }

    private void ChangeStoragePage(int delta)
    {
        storagePage = Mathf.Clamp(storagePage + delta, 0, (storage.SlotCount - 1) / storageSlots.Length);
        tooltip.text = defaultTooltip;
        RefreshView();
    }

    public void RefreshView()
    {
        if (SelectedBuilding == null) return;
        if (ShowingAssembly) { assemblyPanel.Refresh(); return; }
        if (cargo != null)
        {
            cargoDetails.Refresh(metricCaption, metric, tooltip);
            return;
        }
        if (processor != null && recipeSelection != null)
        {
            if (recipeSelection.IsPicking)
            {
                productionGroup.SetActive(false);
                if (panel.sizeDelta.y != recipeSelection.PickerHeight)
                {
                    panel.sizeDelta = new Vector2(inventoryPanelSize.x, recipeSelection.PickerHeight);
                    if (dragHandle != null) dragHandle.ClampToParent();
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
        if (storage != null)
        {
            metric.text = $"{storage.StoredAmount:N0}<size={metricUnitFontSize}> 개</size>";
            metricCaption.text = $"인벤토리   /   {storage.UsedSlotCount} / {storage.SlotCount}칸 사용";
            int pageSize = storageSlots.Length;
            if (storage.SlotCount > pageSize)
                metricCaption.text += $"    {storagePage + 1} / {1 + (storage.SlotCount - 1) / pageSize}";
            for (int i = 0; i < pageSize; i++)
            {
                int index = storagePage * pageSize + i;
                bool visible = index < storage.SlotCount;
                storageSlots[i].gameObject.SetActive(visible);
                ItemBuffer slot = visible ? storage.Slots[index] : null;
                storageSlots[i].SetItem(slot?.Item, slot?.Amount ?? 0, slot?.Item != null
                    ? Mathf.Min(storage.MaxItemsPerSlot, slot.Item.MaxStack) : 0);
            }
            return;
        }
        if (miner == null && processor == null && conveyor == null)
        {
            // 기능 컴포넌트가 없는 구조물에 가짜 운송 속도나 버퍼를 표시하지 않는다.
            metricCaption.text = "건물 크기";
            metric.text = $"{SelectedBuilding.Size.x} × {SelectedBuilding.Size.y}";
            return;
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
    private static string DirectionName(GridDirection direction) => direction switch
    {
        GridDirection.East => "+X", GridDirection.West => "-X",
        GridDirection.North => "+Z", _ => "-Z"
    };

    public void ClearSelection()
    {
        SelectedBuilding = null;
        if (recipeSelection != null) recipeSelection.Bind(null, null);
        miner = null; processor = null; storage = null; conveyor = null;
        cargo = null;
        if (cargoDetails != null) cargoDetails.Bind(null);
        if (assemblyPanel != null) assemblyPanel.gameObject.SetActive(false);
        if (panel != null) panel.gameObject.SetActive(false);
        if (outline != null) outline.Clear();
    }
    private void OnDisable() => ClearSelection();
    private void OnDestroy() { if (closeButton != null) closeButton.onClick.RemoveListener(ClearSelection); }
}
