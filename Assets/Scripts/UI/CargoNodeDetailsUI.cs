using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using ScrollRect = UnityEngine.UI.ScrollRect;

public sealed class CargoNodeDetailsUI : MonoBehaviour
{
    [SerializeField] private ItemDefinition[] items;
    [SerializeField] private Button select;
    [SerializeField] private Button pause;
    [SerializeField] private TMP_Text pauseLabel;
    [SerializeField] private TMP_Text itemName;
    [SerializeField] private TMP_Text quantity;
    [SerializeField] private Image icon;
    [SerializeField] private GameObject picker;
    [SerializeField] private Button back;
    [SerializeField] private Button clear;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private Button itemTemplate;
    [SerializeField, Min(1f)] private float pickerPanelHeight = 542f;
    private readonly List<(RectTransform rect, TMP_Text count)> choices = new();
    private CargoNode node;
    private BuildingDetailsUI details;
    private RectTransform panel;
    private float panelHeight;
    public bool IsPicking => picker.activeSelf;

    private void Awake()
    {
        details = GetComponentInParent<BuildingDetailsUI>();
        panel = (RectTransform)transform.parent;
        panelHeight = panel.sizeDelta.y;
        select.onClick.AddListener(OpenPicker);
        pause.onClick.AddListener(() =>
        {
            node.SetPaused(!node.Paused);
            details.RefreshView();
        });
        back.onClick.AddListener(ClosePicker);
        clear.onClick.AddListener(() => Apply(null));
    }

    public void Bind(CargoNode target)
    {
        node = target;
        ClosePicker();
        gameObject.SetActive(node != null);
        if (node == null) return;
        select.gameObject.SetActive(node.IsOutput);
        pause.gameObject.SetActive(node.IsOutput);
    }

    public void Refresh(TMP_Text caption, TMP_Text metric, TMP_Text tip)
    {
        var belt = node.ConnectedBelt;
        var warehouse = node.Warehouse;
        var item = node.IsOutput ? node.OutputItem : belt != null ? belt.CurrentItem : null;
        int count = warehouse.GetAmount(item);
        caption.text = $"창고   /   {warehouse.Total:N0} / {warehouse.Capacity:N0}";
        string status;
        if (!node.IsConnected) status = "화물망 끊김";
        else if (node.Paused) status = "출고 일시정지";
        else if (node.IsOutput && item == null) status = "아이템 미선택";
        else if (belt == null) status = "컨베이어 미연결";
        else if (!node.IsOutput && warehouse.Total >= warehouse.Capacity) status = "창고 가득 참";
        else if (!node.IsOutput && item == null) status = "입고 대기";
        else if (!node.IsOutput) status = warehouse.AvailableForInput(item) > 0 ? "입고 중" : "저장 상한 도달";
        else if (count == 0) status = "재고 없음";
        else if (warehouse.AvailableForOutput(item) == 0) status = "최소 보유량 도달";
        else status = belt.TransferProgress >= 1 ? "출고 막힘" : "출고 중";
        metric.text = $"<size=34>{status}</size>";
        tip.text = !node.IsConnected ? "노드 뒷면에 엘리베이터 또는 연결된 대형 화물 파이프가 필요합니다." :
            belt == null ? "화살표 방향에 맞춰 컨베이어를 연결하세요." :
            $"연결된 컨베이어   /   {belt.TransportRate * 60:0.##}개/분";
        itemName.text = item != null ? item.ItemName : node.IsOutput ? "출고할 아이템을 선택하세요" : "도착한 아이템이 없습니다";
        quantity.text = item != null ? $"창고 재고   {count:N0}개" : "";
        icon.sprite = item != null ? item.Icon : null;
        icon.enabled = icon.sprite != null;
        pauseLabel.text = node.Paused ? "출고 재개" : "일시정지";
        pause.interactable = node.OutputItem != null;
        if (IsPicking) RefreshCounts();
    }

    private void Apply(ItemDefinition item)
    {
        node.SelectItem(item);
        ClosePicker();
        details.RefreshView();
    }

    public void ClosePicker()
    {
        picker.SetActive(false);
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelHeight);
    }

    private void OpenPicker()
    {
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, pickerPanelHeight);
        picker.SetActive(true);
        clear.interactable = node.OutputItem != null;
        // 목록을 연 순간의 재고를 기준으로 배치하고, 선택 도중에는 수량만 갱신한다.
        int stocked = 0;
        foreach (var item in items)
            if (node.Warehouse.GetAmount(item) > 0) stocked++;
        int availableIndex = 0, emptyIndex = stocked;
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            if (i == choices.Count)
            {
                var button = Instantiate(itemTemplate, scroll.content);
                button.name = item.ID;
                button.onClick.AddListener(() => Apply(item));
                var rect = (RectTransform)button.transform;
                rect.Find("Name").GetComponent<TMP_Text>().text = item.ItemName;
                rect.Find("Icon").GetComponent<Image>().sprite = item.Icon;
                choices.Add((rect, rect.Find("Quantity").GetComponent<TMP_Text>()));
                button.gameObject.SetActive(true);
            }
            int index = node.Warehouse.GetAmount(item) > 0 ? availableIndex++ : emptyIndex++;
            choices[i].rect.anchoredPosition = new Vector2(6 + index % 2 * 308, -6 - index / 2 * 68);
        }
        RefreshCounts();
        MenuElements.ResetScroll(scroll, 12 + (items.Length + 1) / 2 * 68);
    }

    private void RefreshCounts()
    {
        for (int i = 0; i < choices.Count; i++)
        {
            int value = node.Warehouse.GetAmount(items[i]);
            var label = choices[i].count;
            label.text = value > 0 ? $"{value:N0}개" : "재고 없음";
            label.color = value > 0 ? new Color32(102, 224, 199, 255) : new Color32(154, 177, 190, 255);
        }
    }
}
