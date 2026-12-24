using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using ScrollRect = UnityEngine.UI.ScrollRect;

public sealed class AssemblyDetailsUI : MonoBehaviour
{
    [SerializeField] private DraggableUIPanel header;
    [SerializeField] private TMP_Text title;
    [SerializeField] private Button close;
    [Header("제작법 목록")]
    [SerializeField] private GameObject picker;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private Button categoryTemplate;
    [SerializeField] private Button recipeTemplate;
    [SerializeField] private GameObject preview;
    [SerializeField] private TMP_Text itemName;
    [SerializeField] private TMP_Text description;
    [SerializeField] private AssemblyItemIcon product;
    [SerializeField] private AssemblyItemIcon[] requirements;
    [SerializeField] private Button confirm;
    [Header("제작 현황")]
    [SerializeField] private GameObject production;
    [SerializeField] private Button back;
    [SerializeField] private Image statusBackground;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private AssemblyItemIcon[] inputs;
    [SerializeField] private TMP_Text[] inputRates;
    [SerializeField] private AssemblyItemIcon output;
    [SerializeField] private TMP_Text outputRate;
    [SerializeField] private RectTransform fill;
    [SerializeField] private TMP_Text percent;

    private readonly Dictionary<ProcessingRecipeDefinition, RectTransform> indicators = new();
    private BuildingSelectionOutline outline;
    private RecipeProcessor processor;
    private ProcessingRecipeDefinition candidate, displayed;
    private RectTransform spinner;
    private int lastPercent;
    public Vector2 Position => ((RectTransform)transform).anchoredPosition;

    public static bool Supports(RecipeProcessor machine) =>
        machine != null && machine.Definition != null && machine.Definition.InputPorts.Count == 3 &&
        machine.Definition.OutputPorts.Count == 1 && machine.SlotCount == 1 &&
        machine.Definition.SupportedRecipes.All(r => r == null || r.Inputs.Count <= 3);

    private void Awake()
    {
        var owner = GetComponentInParent<BuildingDetailsUI>();
        if (owner != null) close.onClick.AddListener(owner.ClearSelection);
        else close.onClick.AddListener(() => gameObject.SetActive(false));
        confirm.onClick.AddListener(Confirm);
        back.onClick.AddListener(() => { if (processor != null) ShowList(); });
    }

    public void Bind(RecipeProcessor target, string displayName, Vector2 position, BuildingSelectionOutline selection)
    {
        processor = target;
        outline = selection;
        title.text = displayName;
        ((RectTransform)transform).anchoredPosition = position;
        FitPanel();
        BuildList();
        if (processor.Recipe == null) ShowList();
        else ShowProduction();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (isActiveAndEnabled && header != null) FitPanel();
    }

    private void FitPanel()
    {
        var panel = (RectTransform)transform;
        if (panel.parent is not RectTransform parent) return;
        var bounds = parent.rect;
        float scale = Mathf.Min(1f, (bounds.width - 16) / panel.rect.width, (bounds.height - 16) / panel.rect.height);
        panel.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        header.ClampToParent();
    }

    private void BuildList()
    {
        // 프리팹 편집 시 보이는 예시 행은 숨기고 실제 제작법만 목록에 채운다.
        categoryTemplate.gameObject.SetActive(false);
        recipeTemplate.gameObject.SetActive(false);
        MenuElements.Clear(scroll.content);
        indicators.Clear();
        spinner = null;
        var recipes = RecipeSelectionUI.AvailableRecipes(processor.Definition, processor.GetComponent<BuildingInstance>().GridSystem);
        foreach (var section in recipes.GroupBy(r => r.OutputItem.Category))
        {
            var button = Instantiate(categoryTemplate, scroll.content);
            button.name = section.Key.ToString();
            button.transform.Find("Label").GetComponent<TMP_Text>().text = CategoryName(section.Key);
            var arrow = button.transform.Find("Arrow");
            var rows = new List<GameObject>();
            bool expanded = true;
            button.onClick.AddListener(() =>
            {
                expanded = !expanded;
                arrow.localRotation = Quaternion.Euler(0, 0, expanded ? 0 : 180);
                foreach (var row in rows) row.SetActive(expanded);
                scroll.StopMovement();
            });
            button.gameObject.SetActive(true);
            foreach (var recipe in section)
            {
                var row = Instantiate(recipeTemplate, scroll.content);
                var rect = (RectTransform)row.transform;
                row.name = recipe.ID;
                rect.Find("Label").GetComponent<TMP_Text>().text = recipe.OutputItem.ItemName;
                rect.Find("Icon").GetComponent<AssemblyItemIcon>().SetItem(recipe.OutputItem);
                rect.Find("Divider").gameObject.SetActive(rows.Count > 0);
                indicators.Add(recipe, (RectTransform)rect.Find("Running"));
                row.onClick.AddListener(() => Preview(recipe));
                row.gameObject.SetActive(true);
                rows.Add(row.gameObject);
            }
        }
        scroll.StopMovement();
        scroll.content.anchoredPosition = Vector2.zero;
    }

    private void ShowList()
    {
        // 목록 탐색은 제작법이나 예약된 재료에 영향을 주지 않는다.
        production.SetActive(false);
        picker.SetActive(true);
        Preview(null);
        outline.HighlightOutput(processor.transform.Find("Model/Output"));
        Refresh();
    }

    private void Preview(ProcessingRecipeDefinition recipe)
    {
        if (candidate != null && indicators.TryGetValue(candidate, out var previous))
            previous.parent.Find("Selected").gameObject.SetActive(false);
        candidate = recipe;
        preview.SetActive(recipe != null);
        if (recipe == null) return;
        indicators[recipe].parent.Find("Selected").gameObject.SetActive(true);
        itemName.text = recipe.OutputItem.ItemName;
        description.text = !string.IsNullOrWhiteSpace(recipe.OutputItem.Description)
            ? recipe.OutputItem.Description
            : $"{processor.Definition.BuildingName}에서 만드는 {CategoryName(recipe.OutputItem.Category)}입니다.\n한 번에 {recipe.OutputAmount}개를 제작하며 {recipe.ProcessingTime:0.##}초가 걸립니다.";
        product.SetItem(recipe.OutputItem, recipe.OutputAmount);
        for (int i = 0; i < requirements.Length; i++)
        {
            bool used = i < recipe.Inputs.Count;
            requirements[i].gameObject.SetActive(used);
            if (used) requirements[i].SetItem(recipe.Inputs[i].Item, recipe.Inputs[i].Amount);
        }
    }

    private void Confirm()
    {
        if (candidate != null && processor.TrySelectRecipe(0, candidate)) ShowProduction();
    }

    private static string Rate(int amount, float seconds) => $"{60f * amount / seconds:0.##} 개/min";

    private void ShowProduction()
    {
        outline.HighlightOutput(null);
        picker.SetActive(false);
        production.SetActive(true);
        displayed = processor.Recipe;
        lastPercent = -1;
        for (int i = 0; i < inputs.Length; i++)
        {
            bool used = i < displayed.Inputs.Count;
            var input = used ? displayed.Inputs[i] : default;
            inputs[i].SetItem(used ? input.Item : null, used ? processor.Inputs[i].Amount : 0);
            inputRates[i].text = used ? Rate(input.Amount, displayed.ProcessingTime) : "";
        }
        output.SetItem(displayed.OutputItem);
        outputRate.text = Rate(displayed.OutputAmount, displayed.ProcessingTime);
        Refresh();
    }

    public void Refresh()
    {
        if (processor == null) return;
        if (picker.activeSelf)
        {
            RectTransform current = null;
            if (processor.Recipe != null)
                indicators.TryGetValue(processor.Recipe, out current);
            if (spinner != current)
            {
                if (spinner != null) spinner.gameObject.SetActive(false);
                spinner = current;
                if (spinner != null) spinner.gameObject.SetActive(true);
            }
        }
        else if (processor.Recipe == null) ShowList();
        else if (processor.Recipe != displayed) ShowProduction();
        else
        {
            for (int i = 0; i < processor.Inputs.Count; i++)
                inputs[i].SetAmount(processor.Inputs[i].Amount);
            UpdateStatus();
            UpdateProgress();
        }
    }

    private void UpdateStatus()
    {
        // 한 회분의 완성품을 넣을 공간이 없으면 재료가 있어도 제작할 수 없다.
        if (!processor.GetOutput(0).CanAdd(displayed.OutputItem, displayed.OutputAmount))
        {
            SetStatus("출력 필요", new Color32(29, 99, 200, 255));
            return;
        }
        for (int i = 0; i < displayed.Inputs.Count; i++)
        {
            if (processor.Inputs[i].Amount >= displayed.Inputs[i].Amount) continue;
            SetStatus("재료 부족", new Color32(205, 47, 51, 255));
            return;
        }
        SetStatus("진행 중...", new Color32(8, 155, 19, 255));
    }

    private void SetStatus(string label, Color32 color)
    {
        statusBackground.color = color;
        statusLabel.text = label;
    }

    private void Update()
    {
        if (processor == null) return;
        if (production.activeSelf) UpdateProgress();
        else if (spinner != null && spinner.gameObject.activeInHierarchy)
            spinner.Rotate(0, 0, -180f * Time.deltaTime);
    }

    private void UpdateProgress()
    {
        float progress = processor.ProcessingProgress;
        fill.anchorMax = new Vector2(1, progress);
        int value = Mathf.FloorToInt(progress * 100f);
        if (value == lastPercent) return;
        lastPercent = value;
        percent.text = $"{value} %";
    }

    private static string CategoryName(ItemCategory category) => category switch
    {
        ItemCategory.Unassigned => "미지정",
        ItemCategory.RawMaterial => "원재료",
        ItemCategory.MetalResource => "금속 자원",
        ItemCategory.NonMetalResource => "비금속 자원",
        ItemCategory.ProcessedMaterial => "가공 재료",
        ItemCategory.BasicMechanicalPart => "기초 부품",
        ItemCategory.AdvancedMechanicalPart => "심화 부품",
        ItemCategory.CuttingEdgeMechanicalPart => "최첨단 부품",
        ItemCategory.ElectronicComponent => "전자 소자",
        ItemCategory.ElectronicDevice => "전자 장치",
        ItemCategory.AdvancedElectronicDevice => "첨단 전자 장치",
        ItemCategory.CoreDevice => "핵심 장치",
        ItemCategory.CuttingEdgeModule => "최첨단 모듈",
        ItemCategory.FinalObjective => "최종 목표물",
        ItemCategory.EnergyDevice => "에너지 장치",
        ItemCategory.ThermalControlDevice => "열 제어 장치",
        ItemCategory.ProtectiveEquipment => "방호 장비",
        ItemCategory.Pacter => "P.A.C.T.E.R.",
        _ => category.ToString()
    };
}
