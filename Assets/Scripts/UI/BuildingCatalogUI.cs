using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-200)]
public sealed class BuildingCatalogUI : MonoBehaviour
{
    [SerializeField] private BuildingCatalog catalog;
    [SerializeField] private BuildingPlacementManager placementManager;
    [SerializeField] private HotbarUI hotbar;
    [SerializeField] private BuildingDetailsUI details;
    [SerializeField] private GameObject windowLayer;
    [SerializeField] private UnityEngine.UI.Button toggleButton;
    [SerializeField] private UnityEngine.UI.Button demolitionButton;
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [SerializeField] private UnityEngine.UI.ScrollRect scroll;
    [SerializeField] private BuildingCatalogEntryUI entryPrefab;
    [SerializeField] private RectTransform window;
    [SerializeField] private DraggableUIPanel titleBar;
    [SerializeField] private UnityEngine.UI.Button groupTemplate;
    [SerializeField] private UnityEngine.UI.Image modelImage;
    [SerializeField] private TMP_Text buildingName;
    [SerializeField] private TMP_Text buildingKind;
    [SerializeField] private TMP_Text specifications;
    [SerializeField] private TMP_Text description;
    [SerializeField] private UnityEngine.UI.ScrollRect descriptionScroll;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private GameObject contextLayer;
    [SerializeField] private RectTransform contextMenu;
    [SerializeField] private UnityEngine.UI.Button buildButton;
    [SerializeField] private UnityEngine.UI.Button assignButton;
    [SerializeField] private RectTransform dragGhost;
    [SerializeField] private UnityEngine.UI.Image dragImage;
    [SerializeField] private TMP_Text dragName;
    private BuildingDefinition contextBuilding;
    private TMP_Text contextTitle;
    private MilestoneProgress progress;
    private BuildingDefinition draggedBuilding;
    private readonly List<BuildingCatalogEntryUI> entries = new();
    private readonly List<Group> groups = new();
    private BuildingCatalogEntryUI selected;
    private Vector2 initialPosition;
    private sealed class Group
    {
        public BuildingKind kind;
        public RectTransform header, arrow;
        public readonly List<RectTransform> rows = new();
        public bool expanded = true;
    }
    public BuildingCatalog Catalog => catalog;
    public bool IsOpen => windowLayer != null && windowLayer.activeSelf;
    public bool IsContextOpen => contextLayer != null && contextLayer.activeSelf;
    public BuildingDefinition PendingAssignment { get; private set; }
    public IReadOnlyList<BuildingCatalogEntryUI> Entries => entries;

    private void Awake()
    {
        if (placementManager == null) placementManager = FindAnyObjectByType<BuildingPlacementManager>();
        if (hotbar == null) hotbar = FindAnyObjectByType<HotbarUI>();
        if (details == null) details = FindAnyObjectByType<BuildingDetailsUI>();
        initialPosition = window.anchoredPosition;
        toggleButton.onClick.AddListener(Toggle);
        if (placementManager != null && demolitionButton != null)
        {
            demolitionButton.onClick.AddListener(placementManager.ConfirmDemolition);
            placementManager.DemolitionChanged += RefreshDemolitionButton;
            RefreshDemolitionButton();
        }
        closeButton.onClick.AddListener(Close);
        contextTitle = MenuElements.AddContextTitle(contextMenu, buildingName.font);
        buildButton.onClick.AddListener(BuildContextBuilding);
        assignButton.onClick.AddListener(BeginAssignment);
        windowLayer.SetActive(false); contextLayer.SetActive(false); dragGhost.gameObject.SetActive(false);
        progress = placementManager != null ? placementManager.Progress : null;
        if (progress != null) progress.UnlocksChanged += RebuildEntries;
        RebuildEntries();
    }
    private void RefreshDemolitionButton()
    {
        demolitionButton.interactable = placementManager.DemolitionCount > 0;
        demolitionButton.gameObject.SetActive(placementManager.IsDemolitionMode);
    }

    private void Update()
    {
        if (!IsOpen && placementManager != null && placementManager.UIBlocksInput) return;
        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        if (keys.bKey.wasPressedThisFrame) { Toggle(); return; }
        if (!IsOpen) return;
        if (keys.escapeKey.wasPressedThisFrame)
        {
            if (IsContextOpen) HideContext();
            else if (PendingAssignment != null) { PendingAssignment = null; DefaultHint(); }
            else Close();
            return;
        }
        if (PendingAssignment != null)
            for (int i = 0; i < BuildingPlacementManager.HotbarSize; i++)
                if (keys[BuildingPlacementManager.HotbarKey(i)].wasPressedThisFrame) { hotbar.AssignSlot(i, PendingAssignment); break; }
    }
    public void RebuildEntries()
    {
        var previous = selected != null ? selected.Building : null;
        var collapsed = groups.Where(g => !g.expanded).Select(g => g.kind).ToHashSet();
        var scrollPosition = scroll.content.anchoredPosition;
        MenuElements.Clear(scroll.content);
        groups.Clear();
        entries.Clear();
        selected = null;
        if (catalog == null) return;
        var buildings = catalog.Entries.Where(e => e?.building != null && e.building.PlayerBuildable &&
                placementManager.IsUnlocked(e.building))
            .Select(e => e.building).OrderBy(b => b.Kind).ThenBy(b => b.ID);
        foreach (var category in buildings.GroupBy(b => b.Kind))
        {
            var button = Instantiate(groupTemplate, scroll.content);
            button.name = category.Key + "Group";
            button.transform.Find("Label").GetComponent<TMP_Text>().text = KindName(category.Key);
            var group = new Group { kind = category.Key, expanded = !collapsed.Contains(category.Key),
                header = (RectTransform)button.transform,
                arrow = (RectTransform)button.transform.Find("Arrow") };
            groups.Add(group);
            button.onClick.AddListener(() =>
            {
                group.expanded = !group.expanded;
                LayoutGroups();
            });
            button.gameObject.SetActive(true);
            foreach (var building in category)
            {
                var entry = Instantiate(entryPrefab, scroll.content);
                entry.name = building.name;
                entry.Setup(building, this, group.rows.Count == 0);
                group.rows.Add((RectTransform)entry.transform);
                entries.Add(entry);
            }
        }
        scroll.content.anchoredPosition = scrollPosition;
        LayoutGroups();
        SelectEntry(entries.FirstOrDefault(e => e.Building == previous) ?? entries.FirstOrDefault());
    }

    private static string KindName(BuildingKind kind) => kind switch
    {
        BuildingKind.Production => "자원 채취 건물",
        BuildingKind.Processing => "가공 건물",
        BuildingKind.Logistics => "물류 건물",
        BuildingKind.Research => "연구 건물",
        BuildingKind.Infrastructure => "기반 시설",
        _ => "건설 구조물"
    };

    private void LayoutGroups()
    {
        float height = 0;
        foreach (var group in groups)
        {
            if (height > 0) height += 26;
            group.header.anchoredPosition = Vector2.down * height;
            height += group.header.rect.height;
            group.arrow.localRotation = Quaternion.Euler(0, 0, group.expanded ? 0 : 180);
            foreach (var row in group.rows)
            {
                row.gameObject.SetActive(group.expanded);
                if (!group.expanded) continue;
                row.anchoredPosition = Vector2.down * height;
                height += row.rect.height;
            }
        }
        scroll.StopMovement();
        scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        float limit = Mathf.Max(0, height - scroll.viewport.rect.height);
        scroll.content.anchoredPosition = Vector2.up * Mathf.Clamp(scroll.content.anchoredPosition.y, 0, limit);
    }

    public void SelectEntry(BuildingCatalogEntryUI entry)
    {
        if (selected != null) selected.SetSelected(false);
        selected = entry;
        modelImage.gameObject.SetActive(entry != null);
        if (entry == null)
        {
            buildingName.text = buildingKind.text = specifications.text = description.text = "";
            return;
        }
        entry.SetSelected(true);
        var building = entry.Building;
        buildingName.text = catalog.DisplayName(building);
        buildingKind.text = KindName(building.Kind);
        specifications.text = $"크기  {building.Size.x} × {building.Size.y}칸      입력  {building.InputPorts.Count}개      출력  {building.OutputPorts.Count}개";
        modelImage.sprite = catalog.Preview(building);
        string body = building.Description;
        if (string.IsNullOrWhiteSpace(body))
        {
            var products = building.SupportedRecipes.Where(r => r != null && r.OutputItem != null)
                .Select(r => r.OutputItem.ItemName).Distinct();
            body = building.Kind == BuildingKind.Production
                ? $"광맥에 설치하면 자원 종류에 따라 {string.Join(" 또는 ", products)}를 채굴합니다."
                : "생산 가능 품목   " + string.Join(", ", products);
        }
        description.text = body;
        description.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, description.preferredHeight);
        descriptionScroll.StopMovement();
        description.rectTransform.anchoredPosition = Vector2.zero;
    }

    private void OnRectTransformDimensionsChange()
    {
        if (window != null && IsOpen) FitWindow();
    }

    private void FitWindow()
    {
        var bounds = ((RectTransform)window.parent).rect;
        float scale = Mathf.Min(1f, (bounds.width - 32f) / window.rect.width,
            (bounds.height - 150f) / window.rect.height);
        window.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        titleBar.ClampToParent();
    }
    public void Toggle() { if (IsOpen) Close(); else Open(); }
    public void Open()
    {
        if (IsOpen) return;
        placementManager.ExitCurrentMode(); placementManager.UIBlocksInput = true;
        if (details != null) details.ClearSelection();
        window.anchoredPosition = initialPosition;
        windowLayer.SetActive(true);
        SelectEntry(selected);
        FitWindow();
        DefaultHint();
    }
    public void Close()
    {
        HideContext(); EndEntryDrag(); PendingAssignment = null;
        if (windowLayer != null) windowLayer.SetActive(false);
        if (placementManager != null) placementManager.UIBlocksInput = false;
    }
    public void ShowContext(BuildingDefinition building, Vector2 screenPosition)
    {
        if (!IsOpen || building == null || !placementManager.IsUnlocked(building)) return;
        PendingAssignment = null; DefaultHint(); contextBuilding = building;
        contextTitle.text = catalog.DisplayName(building);
        contextLayer.SetActive(true);
        var parent = (RectTransform)contextMenu.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, null, out Vector2 local);
        Rect bounds = parent.rect;
        contextMenu.anchoredPosition = new Vector2(
            Mathf.Clamp(local.x, bounds.xMin + 8, bounds.xMax - contextMenu.rect.width - 8),
            Mathf.Clamp(local.y, bounds.yMin + contextMenu.rect.height + 8, bounds.yMax - 8));
    }
    public void HideContext() { if (contextLayer != null) contextLayer.SetActive(false); contextBuilding = null; }
    public void BuildContextBuilding()
    {
        var building = contextBuilding;
        if (building == null || !placementManager.IsUnlocked(building)) return;
        Close(); placementManager.EnterBuildMode(building);
    }
    public void BeginAssignment()
    {
        PendingAssignment = contextBuilding;
        HideContext();
        if (PendingAssignment != null) hint.text = $"{catalog.DisplayName(PendingAssignment)} 등록: 아래 퀵슬롯을 클릭하거나 1~0 키를 누르세요.";
    }
    public void AssignmentCompleted(int index, BuildingDefinition building)
    {
        PendingAssignment = null; HideContext();
        hint.text = $"{(index == 9 ? 0 : index + 1)}번 퀵슬롯에 {catalog.DisplayName(building)} 등록 완료";
    }
    private void DefaultHint() => hint.text = "우클릭으로 건설하거나 퀵슬롯에 드래그해 등록하세요.";
    public void BeginEntryDrag(BuildingDefinition building, PointerEventData data)
    {
        if (!IsOpen || building == null) return;
        HideContext(); PendingAssignment = null; draggedBuilding = building;
        dragImage.sprite = catalog.Preview(building); dragImage.enabled = dragImage.sprite != null;
        dragName.text = catalog.DisplayName(building); dragGhost.gameObject.SetActive(true); MoveEntryDrag(data);
    }
    public void MoveEntryDrag(PointerEventData data)
    {
        if (draggedBuilding == null) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)dragGhost.parent, data.position, data.pressEventCamera, out Vector2 point))
            dragGhost.anchoredPosition = point + new Vector2(40, -40);
    }
    public void EndEntryDrag() { draggedBuilding = null; if (dragGhost != null) dragGhost.gameObject.SetActive(false); }
    private void OnDisable() => Close();
    private void OnDestroy()
    {
        if (progress != null) progress.UnlocksChanged -= RebuildEntries;
        if (toggleButton != null) toggleButton.onClick.RemoveListener(Toggle);
        if (placementManager != null && demolitionButton != null)
        {
            placementManager.DemolitionChanged -= RefreshDemolitionButton;
            demolitionButton.onClick.RemoveListener(placementManager.ConfirmDemolition);
        }
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        if (buildButton != null) buildButton.onClick.RemoveListener(BuildContextBuilding);
        if (assignButton != null) assignButton.onClick.RemoveListener(BeginAssignment);
    }
}
