using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using ScrollRect = UnityEngine.UI.ScrollRect;

public sealed class WarehouseMenuUI : MonoBehaviour
{
    private enum SortOrder { NameAscending, NameDescending, AmountAscending, AmountDescending }
    private const string SortKey = "Warehouse.SortOrder";
    private static readonly string[] Labels = { "이름 (오름차순)", "이름 (내림차순)", "수량 (오름차순)", "수량 (내림차순)" };
    private static readonly StringComparer Names = StringComparer.Create(CultureInfo.GetCultureInfo("ko-KR"), false);
    private const int Columns = 9;
    private const int RowHeight = 258;

    [SerializeField] private TMP_Text capacity;
    [SerializeField] private TMP_Text percent;
    [SerializeField] private RectTransform fill;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private WarehouseItemUI itemTemplate;
    [SerializeField] private Button sortButton;
    [SerializeField] private TMP_Text sortLabel;
    [SerializeField] private Button dismiss;
    [SerializeField] private Button[] options;

    private readonly List<ItemAmount> items = new();
    private readonly List<WarehouseItemUI> slots = new();
    private WarehouseInventory inventory;
    private SortOrder order;
    private bool dirty;
    public bool SortOpen => dismiss.gameObject.activeSelf;

    private void Awake()
    {
        sortButton.onClick.AddListener(() => dismiss.gameObject.SetActive(!SortOpen));
        dismiss.onClick.AddListener(CloseSort);
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            options[i].onClick.AddListener(() => SelectOrder(index));
        }
    }

    public void Show(WarehouseInventory source)
    {
        int saved = PlayerPrefs.GetInt(SortKey, 0);
        order = saved >= 0 && saved < Labels.Length ? (SortOrder)saved : SortOrder.NameAscending;
        if (inventory != null) inventory.Changed -= MarkDirty;
        inventory = source;
        inventory.Changed += MarkDirty;
        CloseSort();
        Render(true);
    }

    private void OnDisable()
    {
        CloseSort();
        if (inventory != null) inventory.Changed -= MarkDirty;
        inventory = null;
    }

    public void CloseSort() => dismiss.gameObject.SetActive(false);

    private void SelectOrder(int index)
    {
        order = (SortOrder)index;
        PlayerPrefs.SetInt(SortKey, index);
        CloseSort();
        Render(true);
    }

    private int Compare(ItemAmount a, ItemAmount b)
    {
        int result = order switch
        {
            SortOrder.AmountAscending => a.Amount.CompareTo(b.Amount),
            SortOrder.AmountDescending => b.Amount.CompareTo(a.Amount),
            _ => 0
        };
        if (result != 0) return result;
        result = Names.Compare(a.Item.ItemName, b.Item.ItemName);
        if (result == 0) result = string.CompareOrdinal(a.Item.ID, b.Item.ID);
        return order == SortOrder.NameDescending ? -result : result;
    }

    // 여러 번 입출고해도 열려 있는 창은 프레임당 한 번만 갱신한다.
    private void MarkDirty() => dirty = true;
    private void LateUpdate()
    {
        if (dirty && inventory != null) Render(false);
    }

    private void Render(bool resetScroll)
    {
        dirty = false;
        float ratio = inventory.Capacity > 0 ? (float)inventory.Total / inventory.Capacity : 0;
        capacity.text = $"{inventory.Total:N0} / {inventory.Capacity:N0}";
        percent.text = $"{ratio * 100:0.#} %";
        fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1);

        if (resetScroll)
        {
            sortLabel.text = Labels[(int)order];
            int row = 0;
            for (int i = 0; i < options.Length; i++)
            {
                var rect = (RectTransform)options[i].transform;
                rect.gameObject.SetActive(i != (int)order);
                if (i == (int)order) continue;
                rect.anchoredPosition = new Vector2(0, -row * rect.rect.height);
                row++;
            }
        }

        inventory.CopyTo(items);
        items.Sort(Compare);
        for (int i = 0; i < items.Count; i++)
        {
            if (i == slots.Count)
            {
                var slot = Instantiate(itemTemplate, scroll.content);
                ((RectTransform)slot.transform).anchoredPosition =
                    new Vector2(62 + i % Columns * 190, -53 - i / Columns * RowHeight);
                slots.Add(slot);
            }
            slots[i].Bind(items[i]);
            slots[i].gameObject.SetActive(true);
        }
        for (int i = items.Count; i < slots.Count; i++) slots[i].gameObject.SetActive(false);
        int rows = (items.Count + Columns - 1) / Columns;
        float height = rows == 0 ? 0 : rows * RowHeight + 36;
        if (resetScroll) MenuElements.ResetScroll(scroll, height);
        else scroll.content.sizeDelta = new Vector2(0, height);
    }
}
