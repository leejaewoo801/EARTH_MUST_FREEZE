using System.Collections.Generic;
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
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [SerializeField] private UnityEngine.UI.ScrollRect scroll;
    [SerializeField] private BuildingCatalogEntryUI entryPrefab;
    [SerializeField] private TMP_Text countText;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private GameObject contextLayer;
    [SerializeField] private RectTransform contextMenu;
    [SerializeField] private UnityEngine.UI.Button buildButton;
    [SerializeField] private UnityEngine.UI.Button assignButton;
    [SerializeField] private RectTransform dragGhost;
    [SerializeField] private UnityEngine.UI.Image dragImage;
    [SerializeField] private TMP_Text dragName;
    private BuildingDefinition contextBuilding;
    private BuildingDefinition draggedBuilding;
    private readonly List<BuildingCatalogEntryUI> entries = new();
    public BuildingCatalog Catalog => catalog;
    public bool IsOpen => windowLayer != null && windowLayer.activeSelf;
    public bool IsContextOpen => contextLayer != null && contextLayer.activeSelf;
    public BuildingDefinition PendingAssignment { get; private set; }
    public IReadOnlyList<BuildingCatalogEntryUI> Entries => entries;

    private void Awake()
    {
        if (placementManager == null) placementManager = FindFirstObjectByType<BuildingPlacementManager>();
        if (hotbar == null) hotbar = FindFirstObjectByType<HotbarUI>();
        if (details == null) details = FindFirstObjectByType<BuildingDetailsUI>();
        toggleButton.onClick.AddListener(Toggle);
        closeButton.onClick.AddListener(Close);
        buildButton.onClick.AddListener(BuildContextBuilding);
        assignButton.onClick.AddListener(BeginAssignment);
        windowLayer.SetActive(false); contextLayer.SetActive(false); dragGhost.gameObject.SetActive(false);
        RebuildEntries();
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
        foreach (var entry in entries) if (entry != null) { entry.gameObject.SetActive(false); Destroy(entry.gameObject); }
        entries.Clear();
        if (catalog != null)
            foreach (var data in catalog.Entries)
                if (data != null && data.building != null)
                {
                    var entry = Instantiate(entryPrefab, scroll.content);
                    entry.name = data.building.name; entry.Setup(data.building, this); entries.Add(entry);
                }
        countText.text = $"등록된 건물 {entries.Count}종";
        scroll.verticalNormalizedPosition = 1;
    }
    public void Toggle() { if (IsOpen) Close(); else Open(); }
    public void Open()
    {
        if (IsOpen) return;
        placementManager.ExitCurrentMode(); placementManager.UIBlocksInput = true;
        if (details != null) details.ClearSelection();
        windowLayer.SetActive(true); DefaultHint();
    }
    public void Close()
    {
        HideContext(); EndEntryDrag(); PendingAssignment = null;
        if (windowLayer != null) windowLayer.SetActive(false);
        if (placementManager != null) placementManager.UIBlocksInput = false;
    }
    public void ShowContext(BuildingDefinition building, Vector2 screenPosition)
    {
        if (!IsOpen || building == null) return;
        PendingAssignment = null; DefaultHint(); contextBuilding = building;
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
        if (building == null) return;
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
    private void DefaultHint() => hint.text = "우클릭으로 건설 / 퀵슬롯 등록\n항목을 아래 퀵슬롯으로 드래그해도 등록할 수 있습니다.";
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
        if (toggleButton != null) toggleButton.onClick.RemoveListener(Toggle);
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        if (buildButton != null) buildButton.onClick.RemoveListener(BuildContextBuilding);
        if (assignButton != null) assignButton.onClick.RemoveListener(BeginAssignment);
    }
}
