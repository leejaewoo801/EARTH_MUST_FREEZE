using TMPro;
using UnityEngine;

public sealed class WarehouseItemUI : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Image icon;
    [SerializeField] private TMP_Text itemName;
    [SerializeField] private TMP_Text quantity;
    private ItemAmount displayed;

    public void Bind(ItemAmount entry)
    {
        if (entry.Item != displayed.Item)
        {
            icon.sprite = entry.Item.Icon;
            icon.enabled = icon.sprite != null;
            itemName.text = entry.Item.ItemName;
        }
        if (entry.Amount != displayed.Amount) quantity.text = entry.Amount.ToString();
        displayed = entry;
    }
}
