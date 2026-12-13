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
    private Extractor extractor;
    private Smelter smelter;
    private Storage storage;
    private Conveyor conveyor;
    private float refreshTimer;
    private string defaultTooltip;
    private DraggableUIPanel dragHandle;
    private Vector2 inventoryPanelSize;
    private Vector2 initialPanelPosition;
    private int storagePage;
    private RectTransform outputCard;
    private Vector2 outputCardPosition, outputCardSize, outputNameSize, outputCaptionSize;

    public BuildingInstance SelectedBuilding { get; private set; }
    public bool IsOpen => panel != null && panel.gameObject.activeSelf;
    public InventorySlotUI[] StorageSlots => storageSlots;

    private void Awake()
    {
        outline = GetComponent<BuildingSelectionOutline>();
        // 같은 프리팹을 쓰는 다른 정의도 건물 목록에서 지정한 이름으로 구분한다.
        var catalogUI = FindFirstObjectByType<BuildingCatalogUI>();
        if (catalogUI != null) catalog = catalogUI.Catalog;
        // Scene references cannot be stored in a prefab. Explicit scene overrides take priority.
        if (placementManager == null) placementManager = FindFirstObjectByType<BuildingPlacementManager>();
        if (mouseSelector == null) mouseSelector = FindFirstObjectByType<GridMouseSelector>();
        dragHandle = GetComponentInChildren<DraggableUIPanel>(true);
        inventoryPanelSize = panel.sizeDelta;
        initialPanelPosition = panel.anchoredPosition;
        outputCard = (RectTransform)outputSlot.transform.parent;
        outputCardPosition = outputCard.anchoredPosition;
        outputCardSize = outputCard.sizeDelta;
        outputNameSize = outputName.rectTransform.sizeDelta;
        outputCaptionSize = outputCaption.rectTransform.sizeDelta;
        if (closeButton != null) closeButton.onClick.AddListener(ClearSelection);
        panel.gameObject.SetActive(false);
    }

    private void Update()
    {
        if ((placementManager != null && placementManager.IsPlacementMode) ||
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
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
        if (!IsOpen) panel.anchoredPosition = initialPanelPosition;
        SelectedBuilding = building;
        storagePage = 0;
        building.TryGetComponent(out extractor);
        building.TryGetComponent(out smelter);
        building.TryGetComponent(out storage);
        building.TryGetComponent(out conveyor);
        panel.gameObject.SetActive(true);
        productionGroup.SetActive(extractor != null || smelter != null || conveyor != null);
        storageGroup.SetActive(storage != null);
        inputGroup.SetActive(smelter != null);
        float singleWidth = ((RectTransform)productionGroup.transform).rect.width;
        outputCard.anchoredPosition = smelter != null ? outputCardPosition : ((RectTransform)inputGroup.transform).anchoredPosition;
        outputCard.sizeDelta = smelter != null ? outputCardSize : new Vector2(singleWidth, outputCardSize.y);
        float extraWidth = smelter != null ? 0 : singleWidth - outputCardSize.x;
        outputName.rectTransform.sizeDelta = outputNameSize + new Vector2(extraWidth, 0);
        outputCaption.rectTransform.sizeDelta = outputCaptionSize + new Vector2(extraWidth, 0);
        panel.sizeDelta = storage != null ? inventoryPanelSize : new Vector2(inventoryPanelSize.x, productionPanelHeight);
        if (dragHandle != null) dragHandle.ClampToParent();
        title.text = catalog != null ? catalog.DisplayName(building.Definition) : building.Definition.BuildingName;
        subtitle.text = $"시설 정보   /   {building.Origin.x:00}, {building.Origin.z:00}";
        // 단일 포트는 방향, 다중 포트는 개수를 표시한다. 구조물에는 포트가 없다.
        string input = building.HasInput ? "입력  " + PortLabel(building.InputPortCount, building.InputDirection) : "";
        string output = building.HasOutput ? "출력  " + PortLabel(building.OutputPortCount, building.OutputDirection) : "";
        ports.text = building.HasInput && building.HasOutput ? $"{input}     →     {output}" : input + output;
        defaultTooltip = storage != null ? "칸에 마우스를 올리면 아이템과 최대 스택을 확인합니다." : "건물 선택 해제  /  Esc 또는 빈 바닥 클릭";
        if (storage != null && storage.SlotCount > storageSlots.Length)
            defaultTooltip = "PgUp / PgDn   이전 / 다음 페이지";
        tooltip.text = defaultTooltip;
        outline.Show(building, outlineMaterial);
        RefreshView();
        selectionChanged.Invoke();
    }

    private static string PortLabel(int count, GridDirection side) =>
        count == 1 ? DirectionName(side) : $"{count}개";

    private void ChangeStoragePage(int delta)
    {
        storagePage = Mathf.Clamp(storagePage + delta, 0, (storage.SlotCount - 1) / storageSlots.Length);
        tooltip.text = defaultTooltip;
        RefreshView();
    }

    public void RefreshView()
    {
        if (SelectedBuilding == null) return;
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
                storageSlots[i].SetItem(slot?.Item, slot?.Amount ?? 0);
            }
            return;
        }
        if (extractor == null && smelter == null && conveyor == null)
        {
            // 기능 컴포넌트가 없는 구조물에 가짜 운송 속도나 버퍼를 표시하지 않는다.
            metricCaption.text = "건물 크기";
            metric.text = $"{SelectedBuilding.Size.x} × {SelectedBuilding.Size.y}";
            return;
        }
        ItemDefinition incoming = smelter != null && smelter.Recipe != null ? smelter.Recipe.InputItem : null;
        ItemDefinition outgoing = extractor != null ? extractor.OutputItem : smelter != null && smelter.Recipe != null ? smelter.Recipe.OutputItem : conveyor != null ? conveyor.CurrentItem : null;
        int inputAmount = smelter != null ? smelter.InputAmount : 0;
        int outputAmount = extractor != null ? extractor.StoredAmount : smelter != null ? smelter.OutputAmount : conveyor != null ? conveyor.StoredAmount : 0;
        int outputMax = conveyor != null ? 1 : outgoing != null ? outgoing.MaxStack : 0;
        float rate = extractor != null ? extractor.ExtractionRate : smelter != null ? smelter.ProcessingRate : conveyor != null ? conveyor.TransportRate : 0;
        metric.text = $"{rate:0.##}<size={metricUnitFontSize}> 개 / 초</size>";
        metricCaption.text = extractor != null ? "추출 속도" : smelter != null ? "가공 속도 / 출력 기준" : "운송 속도";
        inputName.text = NameOf(incoming);
        inputCount.text = $"{inputAmount:N0} / {(incoming != null ? incoming.MaxStack : 0):N0}";
        outputName.text = NameOf(outgoing);
        outputCount.text = $"{outputAmount:N0} / {outputMax:N0}";
        outputCaption.text = extractor != null ? "추출 광물 / 출력 보관" : conveyor != null ? "운송 중인 아이템" : "출력 보관";
        inputSlot.SetItem(incoming, inputAmount);
        outputSlot.SetItem(outgoing, outputAmount, outputMax);
        progress.fillAmount = smelter != null ? smelter.ProcessingProgress : conveyor != null ? conveyor.TransferProgress : outputMax > 0 ? (float)outputAmount / outputMax : 0;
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
        extractor = null; smelter = null; storage = null; conveyor = null;
        if (panel != null) panel.gameObject.SetActive(false);
        if (outline != null) outline.Clear();
    }
    private void OnDisable() => ClearSelection();
    private void OnDestroy() { if (closeButton != null) closeButton.onClick.RemoveListener(ClearSelection); }
}
