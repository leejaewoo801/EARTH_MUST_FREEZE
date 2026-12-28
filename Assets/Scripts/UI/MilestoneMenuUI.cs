using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MilestoneMenuUI : MonoBehaviour
{
    [SerializeField] private RectTransform tierStrip;
    [SerializeField] private TMP_Text tierName;
    [SerializeField] private TMP_FontAsset tierFont;
    [SerializeField] private RectTransform list;
    [SerializeField] private ScrollRect details;
    [SerializeField] private Button dismiss;
    [SerializeField] private Sprite iconFrame;
    [SerializeField] private ItemDefinition[] items;
    [SerializeField] private ProcessingRecipeDefinition[] recipes;
    [SerializeField] private BuildingCatalog buildings;

    private readonly Dictionary<string, ItemDefinition> itemByName = new();
    private readonly Dictionary<string, ProcessingRecipeDefinition> recipeByName = new();
    private readonly Dictionary<string, BuildingDefinition> buildingByName = new();

    private ProgressionCatalog catalog;
    private TechnologyTier[] tiers;
    private MilestoneDefinition selected;
    private TechnologyTier unlockedTier;
    private int unlockedSubTier;
    private MilestoneProgress progress;
    private static readonly Color UnlockedColor = new Color32(174, 242, 126, 255);
    private static readonly Color UnknownColor = new Color(1, 1, 1, 0.3f);
    private RectTransform selectionMark;
    private CanvasGroup listGroup;
    private (TMP_Text label, RectTransform button, Image connector)[] strip;
    private float focus, startFocus, transitionStart;
    private int targetIndex;
    private const float Duration = 0.28f;
    private static readonly float[] Distances = { 0, 470, 790, 1040, 1230, 1400 };
    private static readonly float[] Sizes = { 98, 48, 36, 28, 22, 18 };
    private static readonly float[] Widths = { 310, 172, 136, 110, 92, 80 };
    private static readonly float[] Opacity = { 1f, 0.76f, 0.5f, 0.36f, 0.24f, 0 };
    private TMP_FontAsset Font => tierName.font;
    public bool HasDetails => details.gameObject.activeSelf;
    public TechnologyTier SelectedTier { get; private set; }

    private void Awake()
    {
        dismiss.onClick.AddListener(HideDetails);
        listGroup = list.gameObject.AddComponent<CanvasGroup>();
        // 해금 목록에는 아직 구현되지 않은 항목도 있어 이름으로 보관한다.
        foreach (var item in items)
            if (item != null) itemByName[item.DisplayName] = item;
        foreach (var recipe in recipes)
            if (recipe != null) recipeByName[recipe.DisplayName] = recipe;
        foreach (var entry in buildings.Entries)
            if (entry.building != null) buildingByName[entry.building.DisplayName] = entry.building;
    }

    public void Show(ProgressionCatalog source, TechnologyTier tier, int subTier = 0, MilestoneProgress state = null)
    {
        progress = state;
        if (catalog != source)
        {
            catalog = source;
            tiers = catalog.Milestones.Select(m => m.Tier).Distinct().OrderBy(t => t).ToArray();
            BuildStrip();
        }
        if (tiers.Length == 0) return;
        unlockedTier = tier;
        unlockedSubTier = subTier;
        int index = System.Array.FindLastIndex(tiers, t => t <= unlockedTier);
        SelectTier(Mathf.Max(0, index), false);
    }

    private void BuildStrip()
    {
        MenuElements.Clear(tierStrip);
        strip = new (TMP_Text, RectTransform, Image)[tiers.Length];
        for (int i = 0; i < tiers.Length; i++)
        {
            int target = i;
            var line = i == 0 ? null : MenuElements.Box(tierStrip, "Connector", 0, 249, 0, 4, Color.white);
            var label = MenuElements.Choice(tierStrip, tierFont, $"Tier{(int)tiers[i]}", $"Tier {(int)tiers[i]}",
                0, 192, Widths[0], 118, Sizes[0], () => SelectTier(target), true);
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = new Vector2(0, 118);
            strip[i] = (label, (RectTransform)label.transform.parent, line);
        }
    }

    private void SelectTier(int index, bool animate = true)
    {
        if (animate && targetIndex == index) return;
        HideDetails();
        startFocus = animate ? focus : index;
        targetIndex = index;
        transitionStart = Time.unscaledTime;
        SelectedTier = tiers[index];
        tierName.text = catalog.GetTierName(SelectedTier);
        BuildList();
        LayoutStrip(startFocus == index ? 1f : 0f);
    }

    private void Update()
    {
        // 메뉴가 게임을 일시정지한 상태에서도 이동하며, 연속 클릭 시 현재 위치에서 다시 시작한다.
        if (focus != targetIndex)
            LayoutStrip(Mathf.SmoothStep(0, 1, (Time.unscaledTime - transitionStart) / Duration));
    }

    private void LayoutStrip(float progress)
    {
        focus = progress >= 1f ? targetIndex : Mathf.Lerp(startFocus, targetIndex, progress);
        listGroup.alpha = tierName.alpha = Mathf.SmoothStep(0, 1, progress * 1.6f);
        listGroup.blocksRaycasts = listGroup.alpha > 0.5f;
        float right = 0, previousFade = 0, previousAlpha = 0;
        for (int i = 0; i < strip.Length; i++)
        {
            var (label, button, connector) = strip[i];
            float offset = i - focus;
            float distance = Mathf.Min(Mathf.Abs(offset), Distances.Length - 1);
            int step = Mathf.Min(Mathf.FloorToInt(distance), Distances.Length - 2);
            float Sample(float[] values) => Mathf.Lerp(values[step], values[step + 1], distance - step);
            float center = 610 + Mathf.Sign(offset) * Sample(Distances);
            float width = Sample(Widths);
            float left = center - width / 2;
            float fade = Mathf.Clamp01(Mathf.Min(left, tierStrip.rect.width - left - width) / 28);
            float alpha = Sample(Opacity);
            button.gameObject.SetActive(fade > 0);
            if (fade > 0)
            {
                button.anchoredPosition = new Vector2(left, -192);
                button.sizeDelta = new Vector2(width, 118);
                label.fontSizeMax = Sample(Sizes);
                label.fontSizeMin = label.fontSizeMax * 0.72f;
                label.alpha = alpha * fade;
            }
            if (connector != null)
            {
                float padding = Mathf.Lerp(14, 26, Mathf.Max(alpha, previousAlpha));
                var line = connector.rectTransform;
                line.anchoredPosition = new Vector2(right + padding, -249);
                line.sizeDelta = new Vector2(Mathf.Max(0, left - right - 2 * padding), 4);
                connector.color = new Color(1, 1, 1, Mathf.Max(alpha, previousAlpha) * fade * previousFade);
            }
            right = left + width;
            previousFade = fade;
            previousAlpha = alpha;
        }
    }

    private void BuildList()
    {
        MenuElements.Clear(list);
        int row = 0;
        foreach (var m in catalog.GetMilestones(SelectedTier))
        {
            if (m.IsTierEntry) continue;
            float y = row++ * 70;
            string number = $"T{(int)m.Tier}-{m.SubTier}";
            if (m.Tier > unlockedTier)
            {
                var unknown = MenuElements.Label(list, Font, $"{number} 미확인", 30, y, 392, 70, 31);
                unknown.color = UnknownColor;
                continue;
            }
            var label = MenuElements.Choice(list, Font, $"Milestone{m.SubTier}",
                $"{number} {m.DisplayName}", 30, y, 392, 70, 31, () => SelectMilestone(m, y));
            if (progress?.IsComplete(m) ?? (m.Tier < unlockedTier || m.UnlockedByDefault || m.SubTier <= unlockedSubTier))
                label.color = UnlockedColor;
        }
        MenuElements.Box(list, "Rule", 0, 0, 3, row * 70 + 4, Color.white);
        selectionMark = MenuElements.Box(list, "Selection", 0, 0, 8, 48, Color.white).rectTransform;
        selectionMark.gameObject.SetActive(false);
    }

    public void HideDetails()
    {
        details.gameObject.SetActive(false);
        selected = null;
        if (selectionMark != null) selectionMark.gameObject.SetActive(false);
    }

    private void SelectMilestone(MilestoneDefinition m, float yOffset)
    {
        if (selected == m) { HideDetails(); return; }
        selected = m;
        selectionMark.anchoredPosition = new Vector2(0, -yOffset - 11);
        selectionMark.gameObject.SetActive(true);
        details.gameObject.SetActive(true);
        var content = details.content;
        MenuElements.Clear(content);
        float y = AddSummary(m);
        var unlocks = catalog.GetUnlocks(m);
        if (unlocks != null)
        {
            y = AddGroup("신규 아이템", unlocks.Items.Select(name =>
                (name, itemByName.GetValueOrDefault(name)?.Icon)), y);
            y = AddGroup("신규 건물", unlocks.Buildings.Select(name =>
                (name, buildings.Preview(buildingByName.GetValueOrDefault(name)))), y);
        }
        var research = new List<(string, Sprite)>();
        foreach (var r in catalog.Research)
            foreach (var level in r.Levels)
                if (level.UnlockMilestone == m) research.Add(($"{r.DisplayName} Lv.{level.Level}", r.Icon));
        y = AddGroup("신규 연구", research, y);
        if (unlocks != null) y = AddGroup("신규 제작법", unlocks.Recipes.Select(name =>
            (name, recipeByName.GetValueOrDefault(name)?.OutputItem?.Icon)), y);
        MenuElements.ResetScroll(details, y + 10);
    }

    private float AddSummary(MilestoneDefinition m)
    {
        var content = details.content;
        MenuElements.Label(content, Font, $"<b>T{(int)m.Tier}-{m.SubTier}  {m.DisplayName}</b>", 30, 18, 606, 38, 26);
        string description = m.UnlockedByDefault ? "티어 진입 시 자동 해금" :
            m.Requirements.Count == 0 ? "선행 마일스톤 완료 시 해금" :
            m.Requirements[0].Type switch
            {
                MilestoneRequirementType.CumulativeProduction => "누적 생산 목표  /  아이템 소모 없음",
                MilestoneRequirementType.FirstProduction => "최초 생산 시 완료  /  아이템 소모 없음",
                _ => "해금에 필요한 납품 재료"
            };
        MenuElements.Label(content, Font, description, 30, 64, 606, 32, 21).color = new Color32(174, 212, 220, 255);
        const float rowHeight = 66;
        bool tracking = progress != null && progress.Available.Contains(m);
        for (int i = 0; i < m.Requirements.Count; i++)
        {
            var q = m.Requirements[i];
            float x = 30 + i % 2 * 314;
            float top = 110 + i / 2 * rowHeight;
            string amount = tracking ? $"{Mathf.Min(q.Amount, progress.Count(m, q)):N0} / {q.Amount:N0}" : $"{q.Amount:N0}개";
            MenuElements.FramedIcon(content, $"Requirement{i + 1}", x, top, 54, iconFrame, q.Item.Icon);
            var label = MenuElements.Label(content, Font, q.Item.DisplayName, x + 66, top, 226, 28, 20);
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = 20;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            MenuElements.Label(content, Font, amount, x + 66, top + 28, 226, 26, 18).color = new Color32(174, 212, 220, 255);
        }
        return 120 + ((m.Requirements.Count + 1) / 2) * rowHeight;
    }

    private float AddGroup(string title, IEnumerable<(string name, Sprite icon)> entries, float y)
    {
        var content = details.content;
        int i = 0;
        foreach (var (name, icon) in entries)
        {
            if (i == 0)
            {
                MenuElements.Box(content, "Divider", 18, y, 632, 1, new Color(1, 1, 1, 0.7f));
                MenuElements.Label(content, Font, title, 30, y + 18, 600, 38, 25);
                y += 78;
            }
            float x = 36 + (i % 5) * 119;
            float top = y + i / 5 * 150;
            MenuElements.FramedIcon(content, name, x + 20, top, 78, iconFrame, icon);
            var label = MenuElements.Label(content, Font, name, x + 5, top + 85, 108, 48, 18, TextAlignmentOptions.Top);
            label.enableAutoSizing = true;
            label.fontSizeMin = 15;
            label.fontSizeMax = 18;
            i++;
        }
        return y + ((i + 4) / 5) * 150;
    }
}
