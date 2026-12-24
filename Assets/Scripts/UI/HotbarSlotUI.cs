using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class HotbarSlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IDropHandler
{
    [SerializeField] private UnityEngine.UI.Image backgroundImage;
    [SerializeField] private UnityEngine.UI.Image iconImage;
    [SerializeField] private TMP_Text keyText;
    [SerializeField] private TMP_Text buildingNameText;
    [SerializeField] private Color normalColor = new(0.08f, 0.14f, 0.18f);
    [SerializeField] private Color selectedColor = new(0.18f, 0.42f, 0.37f);
    [SerializeField] private Color hoverColor = new(0.18f, 0.30f, 0.34f);
    [SerializeField] private Color assignmentColor = new(0.12f, 0.27f, 0.29f);
    private HotbarUI owner;
    private int index;
    private bool hovered;
    public BuildingDefinition Building { get; private set; }
    public void Setup(BuildingPlacementManager.HotbarSlot slot, HotbarUI hotbar, int slotIndex)
    {
        owner = hotbar; index = slotIndex; Building = slot.building;
        keyText.text = index == 9 ? "0" : (index + 1).ToString();
        buildingNameText.text = owner.Catalog != null ? owner.Catalog.DisplayName(Building) : Building != null ? Building.BuildingName : "비어 있음";
        iconImage.sprite = owner.Catalog != null ? owner.Catalog.Preview(Building) : Building != null ? Building.Icon : null;
        iconImage.enabled = iconImage.sprite != null;
    }
    public void Refresh(BuildingDefinition selected, bool assigning)
    {
        buildingNameText.alpha = Building == null || owner.IsUnlocked(Building) ? 1f : 0.45f;
        backgroundImage.color = hovered ? hoverColor : assigning ? assignmentColor : Building != null && selected == Building ? selectedColor : normalColor;
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) owner.ClickSlot(index);
        else if (eventData.button == PointerEventData.InputButton.Right) owner.ClearSlot(index);
    }
    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) => hovered = false;
    public void OnDrop(PointerEventData eventData)
    {
        var entry = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<BuildingCatalogEntryUI>() : null;
        if (entry != null && entry.Building != null) owner.AssignSlot(index, entry.Building);
    }
    private void OnDisable() => hovered = false;
}
