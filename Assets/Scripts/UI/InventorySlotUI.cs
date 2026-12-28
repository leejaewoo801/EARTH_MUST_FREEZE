using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private UnityEngine.UI.Image background;
    [SerializeField] private UnityEngine.UI.Image icon;
    [SerializeField] private TMP_Text itemLabel;
    [SerializeField] private TMP_Text countLabel;
    private ProductionDetailsUI owner;
    private void Awake() => owner = GetComponentInParent<ProductionDetailsUI>();
    private ItemDefinition item;
    private int amount;
    private int capacity;
    private bool hovered;
    private bool rendered;
    [Header("Theme")]
    [SerializeField] private Color emptyColor = new(0.09f, 0.15f, 0.19f);
    [SerializeField] private Color filledColor = new(0.14f, 0.23f, 0.27f);
    [SerializeField] private Color hoverColor = new(0.20f, 0.36f, 0.38f);
    [SerializeField] private Color emptyTextColor = new(0.35f, 0.47f, 0.51f);
    [SerializeField] private Color itemTextColor = new(0.75f, 0.92f, 0.92f);

    public ItemDefinition Item => item;
    public int Amount => amount;

    public void SetItem(ItemDefinition definition, int count, int max = -1)
    {
        int limit = max >= 0 ? max : definition != null ? definition.MaxStack : 0;
        if (rendered && definition == item && count == amount && capacity == limit) return;
        item = definition;
        amount = count;
        capacity = limit;
        rendered = true;
        icon.sprite = item != null ? item.Icon : null;
        icon.enabled = icon.sprite != null;
        itemLabel.gameObject.SetActive(!icon.enabled);
        // Distinct text symbols remain useful when an item has no authored icon.
        itemLabel.text = item == null ? "-" : ShortName(item.ItemName);
        itemLabel.color = item == null ? emptyTextColor : itemTextColor;
        countLabel.text = item == null ? "" : $"{amount}";
        UpdateColor();
        if (hovered) ShowTooltip();
    }

    private static string ShortName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "?";
        string[] words = name.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        string label = words.Length > 1 ? words[words.Length - 1] : name;
        return label.Length <= 5 ? label : label.Substring(0, 5);
    }

    private void UpdateColor() => background.color = hovered ? hoverColor : item == null || amount == 0 ? emptyColor : filledColor;
    private void ShowTooltip() => owner.ShowSlotTooltip(item == null ? "빈 보관 칸" : $"{item.ItemName}  /  {amount:N0} / {capacity:N0}");
    public void OnPointerEnter(PointerEventData eventData) { hovered = true; UpdateColor(); ShowTooltip(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; UpdateColor(); owner.ShowSlotTooltip(null); }
    private void OnDisable() { hovered = false; if (background != null) UpdateColor(); }
}
