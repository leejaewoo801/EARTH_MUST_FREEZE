using System.Collections.Generic;
using UnityEngine;

public class HotbarUI : MonoBehaviour
{
    [SerializeField] private BuildingPlacementManager placementManager;
    [SerializeField] private HotbarSlotUI slotPrefab;
    [SerializeField] private Transform slotParent;
    [SerializeField] private BuildingCatalog catalog;
    private BuildingCatalogUI catalogUI;
    private readonly List<HotbarSlotUI> slots = new();
    public IReadOnlyList<HotbarSlotUI> Slots => slots;
    public BuildingCatalog Catalog => catalog;
    public bool IsAssigning => catalogUI != null && catalogUI.PendingAssignment != null;
    public bool IsUnlocked(BuildingDefinition building) => placementManager.IsUnlocked(building);
    private void Awake()
    {
        if (placementManager == null) placementManager = FindAnyObjectByType<BuildingPlacementManager>();
        catalogUI = FindAnyObjectByType<BuildingCatalogUI>();
    }
    private void Start()
    {
        if (placementManager == null || slotPrefab == null || slotParent == null) return;
        for (int i = 0; i < BuildingPlacementManager.HotbarSize; i++)
        {
            var slot = Instantiate(slotPrefab, slotParent);
            slot.name = "Quickslot" + (i == 9 ? "0" : (i + 1).ToString());
            slots.Add(slot);
        }
        placementManager.HotbarChanged += RefreshBindings;
        RefreshBindings();
    }
    private void Update()
    {
        BuildingDefinition selected = placementManager != null && placementManager.IsBuildMode ? placementManager.SelectedBuilding : null;
        foreach (HotbarSlotUI slot in slots) slot.Refresh(selected, IsAssigning);
    }
    private void RefreshBindings()
    {
        for (int i = 0; i < slots.Count; i++) slots[i].Setup(placementManager.Hotbar[i], this, i);
    }
    public bool AssignSlot(int index, BuildingDefinition building)
    {
        if (building == null || !placementManager.AssignHotbar(index, building)) return false;
        if (catalogUI != null) catalogUI.AssignmentCompleted(index, building);
        return true;
    }
    public bool ClearSlot(int index) => placementManager != null && placementManager.AssignHotbar(index, null);
    public void ClickSlot(int index)
    {
        if (index < 0 || index >= placementManager.Hotbar.Length) return;
        if (IsAssigning) { AssignSlot(index, catalogUI.PendingAssignment); return; }
        BuildingDefinition building = placementManager.Hotbar[index].building;
        if (building == null) return;
        if (catalogUI != null) catalogUI.Close();
        placementManager.EnterBuildMode(building);
    }
    private void OnDestroy() { if (placementManager != null) placementManager.HotbarChanged -= RefreshBindings; }
}
