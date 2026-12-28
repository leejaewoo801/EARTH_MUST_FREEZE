using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchMenuUI : MonoBehaviour
{
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform tooltip;
    [SerializeField] private TMP_Text description;
    [SerializeField] private Sprite iconFrame;
    private const float RowHeight = 260;
    private const float LevelSpacing = 236f;
    private const float IconGap = 16f;
    private RectTransform hovered;
    private RectTransform screen;

    private void Awake()
    {
        screen = (RectTransform)tooltip.GetComponentInParent<Canvas>().rootCanvas.transform;
        tooltip.anchorMin = tooltip.anchorMax = tooltip.pivot = Vector2.up;
    }

    public void Show(ProgressionCatalog catalog)
    {
        HideInfo();
        if (scroll.content.childCount == 0)
            for (int i = 0; i < catalog.Research.Count; i++) AddRow(catalog.Research[i], i);
        MenuElements.ResetScroll(scroll, catalog.Research.Count * RowHeight + 92);
    }

    private void AddRow(ResearchDefinition research, int index)
    {
        var tint = index % 2 == 0 ? new Color32(4, 38, 47, 255) : new Color32(1, 22, 27, 255);
        var row = MenuElements.Box(scroll.content, research.ID, 62, 46 + index * RowHeight, 1796, RowHeight, tint);
        var title = MenuElements.Label(row.transform, description.font, research.DisplayName, 38, 15, 1500, 64, 40);
        title.fontStyle = FontStyles.Bold;
        // Lv.0은 연구 전의 기준값이다. 실제 연구 가능한 단계만 나열한다.
        int count = research.Levels.Count - 1;
        if (count > 1)
            MenuElements.Box(row.transform, "Connector", 134, 164, (count - 1) * LevelSpacing, 3, MenuElements.IconColor);
        for (int i = 1; i <= count; i++)
        {
            var level = research.Levels[i];
            float x = 82 + (i - 1) * LevelSpacing;
            var frame = MenuElements.FramedIcon(row.transform, $"Level{i}", x, 115, 104, iconFrame, research.Icon);
            frame.color = MenuElements.IconColor;
            frame.raycastTarget = true;
            frame.gameObject.AddComponent<ResearchNodeUI>().Initialize(this, frame, Describe(research, level));
            MenuElements.Label(row.transform, description.font, $"Lv.{i}", x, 222, 104, 30, 18,
                TextAlignmentOptions.Center).color = new Color32(177, 208, 215, 255);
        }
    }

    private static string Describe(ResearchDefinition research, ResearchLevelData level)
    {
        var text = new StringBuilder($"<size=28><b>{research.DisplayName}  Lv.{level.Level}</b></size>\n");
        foreach (var effect in level.Effects)
            text.Append(effect.Type switch
            {
                ResearchEffectType.ProductionSpeed => $"생산 속도 {effect.Value * 100:0.#}%   ",
                ResearchEffectType.ProductionYield => $"생산 수율 {effect.Value * 100:0.#}%   ",
                ResearchEffectType.TransportCapacity => $"분당 운송량 {effect.Value:0}개",
                ResearchEffectType.StabilizationLevel => $"최대 안정화 레벨 {effect.Value:0}",
                _ => ""
            });
        void Field(string key, string value) =>
            text.Append($"\n<color=#A5CBD5>{key}</color><indent=110>{value}</indent>");

        text.Append("\n");
        Field("연구 시설", research.ResearchBuilding.DisplayName);
        var m = level.UnlockMilestone;
        if (m != null) Field("해금 조건", $"T{(int)m.Tier}-{m.SubTier} {m.DisplayName}");
        Field("적용 대상", string.Join(", ", research.TargetBuildings.Select(b => $"<nobr>{b.DisplayName}</nobr>")));
        Field("연구 재료", string.Join("\n", level.Requirements.Select(q => $"{q.Item.DisplayName}<pos=465>{q.Amount:N0}개")));
        return text.ToString();
    }

    internal void ShowInfo(RectTransform node, string text)
    {
        hovered = node;
        tooltip.gameObject.SetActive(true);
        description.text = text;
        float height = Mathf.Max(228, description.GetPreferredValues(text, tooltip.rect.width - 44, Mathf.Infinity).y + 48);
        tooltip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        PositionInfo();
    }

    private void LateUpdate()
    {
        if (hovered != null) PositionInfo();
    }

    private void PositionInfo()
    {
        var parent = (RectTransform)tooltip.parent;
        // 고정 크기의 메뉴 레이아웃과 실제 화면 비율이 다를 수 있어 같은 좌표계에서 비교한다.
        Vector2 InParent(RectTransform rect, Vector2 point) =>
            parent.InverseTransformPoint(rect.TransformPoint(point));
        var min = InParent(screen, screen.rect.min);
        var max = InParent(screen, screen.rect.max);
        var icon = InParent(hovered, hovered.rect.max);
        var size = tooltip.rect.size;
        float x = icon.x + IconGap;
        if (x + size.x > max.x)
            x = InParent(hovered, hovered.rect.min).x - IconGap - size.x;
        float top = Mathf.Min(max.y, InParent(scroll.viewport, scroll.viewport.rect.max).y);
        float y = Mathf.Clamp(icon.y, min.y + size.y, top);
        tooltip.anchoredPosition = new Vector2(Mathf.Clamp(x, min.x, max.x - size.x) - parent.rect.xMin,
            y - parent.rect.yMax);
    }

    internal void HideInfo()
    {
        hovered = null;
        tooltip.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (tooltip != null) HideInfo();
    }
}
