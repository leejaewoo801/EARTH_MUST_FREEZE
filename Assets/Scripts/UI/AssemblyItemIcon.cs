using TMPro;
using UnityEngine;

[RequireComponent(typeof(UnityEngine.UI.Image))]
public sealed class AssemblyItemIcon : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Image itemIcon;
    [SerializeField] private TMP_Text quantity;
    [SerializeField] private TMP_Text itemName;
    private int lastAmount = -1;

    public void SetItem(ItemDefinition item, int amount = 0)
    {
        // 슬롯 테두리와 바탕은 유지하고 그 위의 아이콘만 교체한다.
        GetComponent<UnityEngine.UI.Image>().color = item == null ? new Color32(68, 68, 68, 255) : Color.white;
        itemIcon.sprite = item != null ? item.Icon : null;
        itemIcon.enabled = itemIcon.sprite != null;
        if (itemName != null) itemName.text = item != null ? item.ItemName : "";
        if (TryGetComponent<AssemblyMaterialTooltip>(out var tooltip)) tooltip.SetItem(item);
        if (quantity != null) quantity.gameObject.SetActive(item != null);
        if (item != null) SetAmount(amount);
    }

    public void SetAmount(int amount)
    {
        if (quantity == null || lastAmount == amount) return;
        lastAmount = amount;
        quantity.text = amount.ToString();
    }
}
