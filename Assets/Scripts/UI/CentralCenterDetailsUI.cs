using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

// 기존 상세 창의 제목, 드래그, 닫기 및 카메라 이동을 그대로 사용한다.
public sealed class CentralCenterDetailsUI : MonoBehaviour
{
    private static readonly Color Accent = new Color32(103, 228, 202, 255);
    private static readonly Color Muted = new Color32(165, 194, 204, 255);
    private static readonly Color Surface = new Color32(28, 56, 68, 255);
    [SerializeField] private TMP_Text caption, title, status, nextText, approveText;
    [SerializeField] private Button next, approve;
    [SerializeField] private RectTransform materialTemplate;
    private RectTransform Root => (RectTransform)transform;
    private readonly List<(RectTransform card, TMP_Text name, TMP_Text count, RectTransform fill)> rows = new();
    private CentralTechnologyCenter center;
    private MilestoneDefinition displayed;

    private void Awake()
    {
        next.onClick.AddListener(Cycle);
        approve.onClick.AddListener(Approve);
    }

    public void Bind(CentralTechnologyCenter target)
    {
        center = target;
        displayed = null;
        gameObject.SetActive(center != null);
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
        var card = Instantiate(materialTemplate, Root);
        card.name = $"Material{index}";
        card.anchoredPosition += new Vector2(index % 2 * (card.rect.width + 12), -index / 2 * (card.rect.height + 8));
        rows.Add((card, card.Find("Name").GetComponent<TMP_Text>(), card.Find("Count").GetComponent<TMP_Text>(),
            (RectTransform)card.Find("Fill")));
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
            row.fill.sizeDelta = new Vector2(row.card.rect.width * Mathf.Clamp01((float)have / q.Amount), 3);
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
        var panel = (RectTransform)Root.parent;
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, 120 + y + 124);
    }
}
