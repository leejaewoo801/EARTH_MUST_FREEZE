using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 시설 정보 프리팹의 버튼 원본을 재사용한다. 선택은 해당 설비 인스턴스에만 전달한다.
public sealed class RecipeSelectionUI : MonoBehaviour
{
    [SerializeField] private RectTransform slots;
    [SerializeField] private Button slotTemplate;
    [SerializeField] private RectTransform picker;
    [SerializeField] private TMP_Text pickerTitle;
    [SerializeField] private Button optionTemplate;
    [SerializeField] private Button back;
    [SerializeField] private Button clear;
    [SerializeField] private Button previous;
    [SerializeField] private Button next;
    [SerializeField] private TMP_Text pageLabel;
    [SerializeField] private Color activeColor;
    [SerializeField] private Color idleColor;
    [SerializeField, Min(1)] private int pageSize = 5;
    [SerializeField, Min(0)] private float gap = 8f;

    private sealed class Row
    {
        public Button button;
        public TMP_Text label, detail, action;
        public Image marker;
    }

    private readonly List<Row> slotRows = new();
    private readonly List<Row> choices = new();
    private readonly List<ProcessingRecipeDefinition> available = new();
    private BuildingDetailsUI details;
    private BuildingSelectionOutline outline;
    private RecipeProcessor processor;
    private int selectedSlot, page;
    public bool IsPicking => picker.gameObject.activeSelf;
    public float RowsHeight => processor != null ? processor.SlotCount * Step(slotTemplate) : 0f;
    public float PickerHeight => -picker.anchoredPosition.y + picker.sizeDelta.y + 20f;
    private float Step(Button template) => ((RectTransform)template.transform).sizeDelta.y + gap;

    private void Awake()
    {
        details = GetComponentInParent<BuildingDetailsUI>();
        outline = GetComponentInParent<BuildingSelectionOutline>();
        back.onClick.AddListener(ClosePicker);
        clear.onClick.AddListener(() => Apply(null));
        previous.onClick.AddListener(() => ShowPage(page - 1));
        next.onClick.AddListener(() => ShowPage(page + 1));
    }

    private Row Clone(Button template, int index, string prefix)
    {
        var button = Instantiate(template, template.transform.parent);
        var root = (RectTransform)button.transform;
        root.name = prefix + (index + 1);
        root.anchoredPosition += Vector2.down * (Step(template) * index);
        return new Row
        {
            button = button,
            label = root.Find("Label").GetComponent<TMP_Text>(),
            detail = root.Find("Detail").GetComponent<TMP_Text>(),
            action = root.Find("Action").GetComponent<TMP_Text>(),
            marker = root.Find("Marker").GetComponent<Image>()
        };
    }

    public void Bind(RecipeProcessor target, BuildingInstance building)
    {
        outline.HighlightOutput(null);
        processor = target;
        picker.gameObject.SetActive(false);
        slots.gameObject.SetActive(processor != null);
        available.Clear();
        if (processor == null) return;

        var definition = processor.Definition;
        available.AddRange(AvailableRecipes(definition, building.GridSystem));

        while (slotRows.Count < processor.SlotCount)
        {
            int index = slotRows.Count;
            var row = Clone(slotTemplate, index, "RecipeSlot");
            row.button.gameObject.AddComponent<RecipeSlotHover>().Initialize(this, index);
            row.button.onClick.AddListener(() => OpenPicker(index));
            slotRows.Add(row);
        }
        for (int i = 0; i < slotRows.Count; i++)
        {
            var row = slotRows[i];
            row.button.gameObject.SetActive(i < processor.SlotCount);
            if (i >= processor.SlotCount) continue;
            if (definition.RecipePerOutput)
            {
                var cell = building.GetOutputPort(i).Cell;
                row.label.text = $"출력 {i + 1}   ({cell.x:00}, {cell.z:00})";
            }
            else row.label.text = "제작법";
        }
        RefreshSlots();
    }

    internal static IEnumerable<ProcessingRecipeDefinition> AvailableRecipes(ProcessingBuildingDefinition definition, GridSystem grid)
    {
        var seen = new HashSet<ProcessingRecipeDefinition>();
        var first = definition.DefaultRecipe;
        if (first != null && first.CanProcess && definition.SupportsRecipe(first) && grid.IsUnlocked(first) && seen.Add(first))
            yield return first;
        foreach (var recipe in definition.SupportedRecipes)
            if (recipe != null && recipe.Building == definition && recipe.CanProcess && grid.IsUnlocked(recipe) && seen.Add(recipe))
                yield return recipe;
    }

    public void RefreshSlots()
    {
        if (processor == null || IsPicking) return;
        for (int i = 0; i < processor.SlotCount; i++)
        {
            var row = slotRows[i];
            var recipe = processor.GetRecipe(i);
            float progress = processor.GetProgress(i);
            bool multi = processor.SlotCount > 1;
            row.marker.color = (multi ? progress > 0f : recipe != null) ? activeColor : idleColor;
            row.detail.text = recipe != null ? recipe.DisplayName : "미선택";
            if (recipe == null) row.action.text = "제작법 선택";
            else if (multi)
                row.action.text = $"<color=#DDEFEF>{Mathf.FloorToInt(progress * 100)}%  보관 {processor.GetOutput(i).Amount}개</color>  변경";
            else row.action.text = $"보관 {processor.GetOutput(i).Amount}개    변경";
        }
    }

    internal void HoverSlot(int slot)
    {
        if (IsPicking) return;
        Transform output = null;
        if (processor != null && processor.Definition.UsesOutputPorts && slot >= 0 && slot < processor.SlotCount)
        {
            string path = processor.Definition.RecipePerOutput ? $"Model/Output_{slot + 1}" : "Model/Output";
            output = processor.transform.Find(path);
        }
        outline.HighlightOutput(output);
    }

    private void OpenPicker(int slot)
    {
        HoverSlot(slot);
        selectedSlot = slot;
        pickerTitle.text = processor.Definition.RecipePerOutput ? $"출력 {slot + 1}   /   제작법 선택" : "제작법 선택";
        slots.gameObject.SetActive(false);
        float height = 148f + Mathf.Clamp(available.Count, 1, pageSize) * Step(optionTemplate);
        picker.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        if (available.Count == 0) pickerTitle.text = "사용 가능한 제작법이 없습니다";
        picker.gameObject.SetActive(true);
        picker.SetAsLastSibling();
        ShowPage(Mathf.Max(0, available.IndexOf(processor.GetRecipe(slot))) / pageSize);
        details.RefreshView();
    }

    public void ClosePicker()
    {
        outline.HighlightOutput(null);
        picker.gameObject.SetActive(false);
        slots.gameObject.SetActive(true);
        GetComponent<ProductionDetailsUI>().UpdateLayout();
        details.RefreshView();
    }

    private void Apply(ProcessingRecipeDefinition recipe)
    {
        if (processor != null && processor.TrySelectRecipe(selectedSlot, recipe)) ClosePicker();
    }

    private void ShowPage(int requested)
    {
        int pages = Mathf.Max(1, (available.Count + pageSize - 1) / pageSize);
        page = Mathf.Clamp(requested, 0, pages - 1);
        previous.gameObject.SetActive(page > 0);
        next.gameObject.SetActive(page + 1 < pages);
        pageLabel.text = pages > 1 ? $"{page + 1} / {pages}" : "";
        clear.interactable = processor.GetRecipe(selectedSlot) != null;
        while (choices.Count < Mathf.Min(pageSize, available.Count))
        {
            int index = choices.Count;
            var row = Clone(optionTemplate, index, "RecipeOption");
            row.button.onClick.AddListener(() => Apply(available[page * pageSize + index]));
            choices.Add(row);
        }

        for (int i = 0; i < choices.Count; i++)
        {
            int index = page * pageSize + i;
            var row = choices[i];
            row.button.gameObject.SetActive(index < available.Count);
            if (index >= available.Count) continue;
            var recipe = available[index];
            bool selected = processor.GetRecipe(selectedSlot) == recipe;
            row.marker.color = selected ? activeColor : idleColor;
            row.label.text = $"{recipe.DisplayName}  ×{recipe.OutputAmount}     {recipe.ProcessingTime:0.##}초";
            var cost = new StringBuilder();
            foreach (var input in recipe.Inputs)
            {
                if (cost.Length > 0) cost.Append("   +   ");
                cost.Append(input.Item.ItemName).Append(" ×").Append(input.Amount);
            }
            row.detail.text = cost.ToString();
            int stored = processor.GetStoredOutput(selectedSlot, recipe.OutputItem);
            row.action.text = selected ? "선택 중" : stored > 0 ? $"보관 {stored}개" : "선택";
        }
    }
}
