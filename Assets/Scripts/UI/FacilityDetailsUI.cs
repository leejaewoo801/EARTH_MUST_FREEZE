using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 공통 제목 표시줄과 요약 카드. 조작이 필요한 본문은 해당 변형 프리팹에만 둔다.
public sealed class FacilityDetailsUI : MonoBehaviour
{
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text subtitle;
    [SerializeField] private TMP_Text ports;
    [SerializeField] private GameObject summary;
    [SerializeField] private TMP_Text metricCaption;
    [SerializeField] private TMP_Text metric;
    [SerializeField] private Image preview;
    [SerializeField] private TMP_Text tooltip;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button focusButton;
    [SerializeField] private DraggableUIPanel dragHandle;
    [SerializeField] private ProductionDetailsUI production;
    [SerializeField] private CentralCenterDetailsUI delivery;
    [SerializeField] private CargoNodeDetailsUI cargo;

    private BuildingInstance target;
    private CentralTechnologyCenter center;
    private RectTransform Panel => (RectTransform)transform;
    public Vector2 Position => Panel.anchoredPosition;

    private void Awake()
    {
        var owner = GetComponentInParent<BuildingDetailsUI>();
        closeButton.onClick.AddListener(owner.ClearSelection);
        focusButton.onClick.AddListener(owner.FocusSelectedBuilding);
    }

    public void Bind(BuildingInstance building, string displayName, Vector2 position, Sprite icon)
    {
        target = building;
        Panel.anchoredPosition = position;
        title.text = displayName;
        subtitle.text = $"위치   {building.Origin.x:00}, {building.Origin.z:00}      크기   {building.Size.x} × {building.Size.y}";
        string input = building.HasInput ? "입력  " + PortLabel(building.InputPortCount, building.InputDirection) : "";
        string output = building.HasOutput ? "출력  " + PortLabel(building.OutputPortCount, building.OutputDirection) : "";
        ports.text = building.HasInput && building.HasOutput ? $"{input}     →     {output}" : input + output;
        preview.sprite = icon != null ? icon : building.Definition.Icon;
        preview.enabled = preview.sprite != null;

        if (production != null) production.Bind(building);
        else if (cargo != null) cargo.Bind(building.GetComponent<CargoNode>());
        else if (delivery != null)
        {
            building.TryGetComponent(out center);
            delivery.Bind(center);
            summary.SetActive(center == null);
        }
        Refresh();
        FitPanel();
    }

    public bool TryClosePicker()
    {
        if (cargo != null && cargo.IsPicking) cargo.ClosePicker();
        else if (production != null && production.IsPicking) production.ClosePicker();
        else return false;
        return true;
    }

    public void Refresh()
    {
        if (production != null)
        {
            summary.SetActive(!production.IsPicking);
            tooltip.gameObject.SetActive(!production.IsPicking);
            production.Refresh();
        }
        else if (cargo != null) cargo.Refresh(metricCaption, metric, tooltip);
        else if (center != null)
        {
            delivery.Refresh();
            tooltip.text = center.CargoConnected ? "화물망 연결됨   /   잉여 재료는 창고 여유분까지 입고됩니다." :
                "화물망 미연결   /   잉여 재료는 컨베이어에 남습니다.";
        }
        else RefreshSummary();
    }

    private void RefreshSummary()
    {
        switch (target.Definition)
        {
            case LogisticsBuildingDefinition logistics when logistics.AddsInventoryCapacity:
                var stock = target.GridSystem.Warehouse;
                metric.text = $"+{logistics.AddedInventoryCapacity:N0}";
                tooltip.text = $"창고 보관량   {stock.Total:N0} / {stock.Capacity:N0}";
                break;
            case LogisticsBuildingDefinition { Type: LogisticsType.CargoPipe }:
                metric.text = target.GridSystem.CargoNetwork.IsConnected(target) ? "연결됨" : "미연결";
                break;
            case ResearchBuildingDefinition lab:
                metric.text = $"{lab.SupportedResearch.Count}종";
                break;
            case InfrastructureBuildingDefinition { IsStabilizer: true } stabilizer:
                metric.text = stabilizer.ConsumedItem != null ? stabilizer.ConsumedItem.ItemName : "없음";
                tooltip.text = $"소모 주기   {stabilizer.ConsumptionIntervalSeconds:0.##}초";
                break;
            default:
                metric.text = $"{target.Size.x} × {target.Size.y}";
                break;
        }
    }

    private void OnRectTransformDimensionsChange()
    {
        if (target != null && isActiveAndEnabled) FitPanel();
    }

    private void FitPanel()
    {
        if (Panel.parent is not RectTransform parent || parent.rect.height <= 0 || parent.rect.width <= 0) return;
        float scale = Mathf.Min(1f, Mathf.Min((parent.rect.height - 16) / Panel.rect.height, (parent.rect.width - 16) / Panel.rect.width));
        Panel.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        dragHandle.ClampToParent();
    }

    private static string PortLabel(int count, GridDirection side) =>
        count == 1 ? DirectionName(side) : $"{count}개";
    private static string DirectionName(GridDirection direction) => direction switch
    {
        GridDirection.East => "+X", GridDirection.West => "-X",
        GridDirection.North => "+Z", _ => "-Z"
    };
}
