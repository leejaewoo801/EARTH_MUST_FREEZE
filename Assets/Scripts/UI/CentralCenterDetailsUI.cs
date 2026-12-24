using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

// 기존 상세 창의 제목, 드래그, 닫기 및 카메라 이동을 그대로 사용한다.
internal sealed class CentralCenterDetailsUI
{
    private static readonly Color Accent = new Color32(103, 228, 202, 255);
    private static readonly Color Muted = new Color32(165, 194, 204, 255);
    private static readonly Color Surface = new Color32(28, 56, 68, 255);
    private readonly RectTransform root;
    private readonly TMP_FontAsset font;
    private readonly TMP_Text caption, title, status, nextText, approveText;
    private readonly Button next, approve;
    private readonly List<(RectTransform card, TMP_Text name, TMP_Text count, RectTransform fill)> rows = new();
    private CentralTechnologyCenter center;
    private MilestoneDefinition displayed;

    public CentralCenterDetailsUI(RectTransform panel, TMP_FontAsset font)
    {
        this.font = font;
        root = MenuElements.Box(panel, "MilestoneDelivery", 32, 120, 636, 364, Color.clear).rectTransform;
        caption = MenuElements.Label(root, font, "", 0, 0, 424, 28, 19);
        caption.color = Accent;
        title = MenuElements.Label(root, font, "", 0, 28, 440, 46, 30);
        title.fontStyle = FontStyles.Bold;
        title.enableAutoSizing = true;
        title.fontSizeMin = 20;
        title.fontSizeMax = 30;
        next = ActionButton("NextGoal", 456, 12, 180, Cycle, out nextText);
        status = MenuElements.Label(root, font, "", 0, 0, 390, 52, 19);
        status.color = Muted;
        approve = ActionButton("Approve", 410, 0, 226, Approve, out approveText);
    }

    private Button ActionButton(string name, float x, float y, float width, UnityEngine.Events.UnityAction onClick,
        out TMP_Text label)
    {
        var image = MenuElements.Box(root, name, x, y, width, 52, Surface);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        var colors = button.colors;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
        colors.disabledColor = Color.white;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        label = MenuElements.Label(image.transform, font, "", 0, 0, width, 52, 20, TextAlignmentOptions.Center);
        label.fontStyle = FontStyles.Bold;
        return button;
    }

    public void Bind(CentralTechnologyCenter target)
    {
        center = target;
        displayed = null;
        root.gameObject.SetActive(center != null);
    }

    private void Cycle()
    {
        if (center == null) return;
        var state = center.Progress;
        var goals = state.Available;
        for (int i = 0; i < goals.Count; i++)
            if (goals[i] == displayed)
            {
                state.Select(goals[(i + 1) % goals.Count]);
                break;
            }
        Refresh();
    }

    private void Approve()
    {
        if (center != null && center.TryApprove(displayed)) Refresh();
    }

    private void AddRow(int index)
    {
        var card = MenuElements.Box(root, $"Material{index}", index % 2 * 324, 84 + index / 2 * 52, 312, 44, Surface);
        var name = MenuElements.Label(card.transform, font, "", 12, 0, 182, 41, 19);
        name.enableAutoSizing = true;
        name.fontSizeMin = 14;
        name.fontSizeMax = 19;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        var count = MenuElements.Label(card.transform, font, "", 194, 0, 106, 41, 18, TextAlignmentOptions.Right);
        var fill = MenuElements.Box(card.transform, "Fill", 0, 41, 0, 3, Accent);
        rows.Add((card.rectTransform, name, count, fill.rectTransform));
    }

    public void Refresh()
    {
        var state = center.Progress;
        displayed = state.Selected;
        int n = displayed != null ? displayed.Requirements.Count : 0;
        bool delivery = state.RequiresDelivery;
        caption.text = displayed == null ? "모든 마일스톤 달성" :
            delivery ? "마일스톤   /   컨베이어 납품" : "생산 기록   /   아이템 소모 없음";
        title.text = displayed == null ? "기술 개발 완료" :
            (displayed.IsTierEntry ? $"T{(int)displayed.Tier} 진입" : $"T{(int)displayed.Tier}-{displayed.SubTier}") +
            $"   {displayed.DisplayName}";
        next.gameObject.SetActive(state.Available.Count > 1);
        nextText.text = $"목표 변경  ({state.Available.Count})";
        while (rows.Count < n) AddRow(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            row.card.gameObject.SetActive(i < n);
            if (i >= n) continue;
            var q = displayed.Requirements[i];
            int have = state.Count(displayed, q);
            row.name.text = q.Item.DisplayName;
            row.count.text = $"{Mathf.Min(have, q.Amount):N0} / {q.Amount:N0}";
            row.count.color = have >= q.Amount ? Accent : Color.white;
            row.fill.sizeDelta = new Vector2(312 * Mathf.Clamp01((float)have / q.Amount), 3);
        }

        float y = 100 + Mathf.Max(1, (n + 1) / 2) * 52;
        status.rectTransform.anchoredPosition = Vector2.down * y;
        status.text = center.CanApprove ? "납품 완료   /   승인하면 해금됩니다." :
            state.LastCompleted != null ? $"최근 완료   {state.LastCompleted.DisplayName}" : "요구 수량을 채운 뒤 직접 승인하세요.";
        approve.gameObject.SetActive(displayed != null);
        ((RectTransform)approve.transform).anchoredPosition = new Vector2(410, -y);
        approve.interactable = center.CanApprove;
        approve.image.color = approve.interactable ? Accent : Surface;
        approveText.color = approve.interactable ? new Color32(6, 36, 44, 255) : Muted;
        approveText.text = !delivery ? "생산 시 자동 완료" : approve.interactable ? "해금 승인" : "재료 납품 중";
        var panel = (RectTransform)root.parent;
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, 120 + y + 124);
    }
}
