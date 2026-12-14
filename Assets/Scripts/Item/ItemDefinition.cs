using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory/Item Definition")]
public class ItemDefinition : UnlockableDefinition
{
    // 비어 있던 분류를 원재료로 간주하지 않는다.
    [SerializeField] private ItemCategory category = ItemCategory.Unassigned;
    public ItemCategory Category => category;

    [Header("Item")]
    [SerializeField] private string itemName;
    [SerializeField] private Sprite icon;
    [SerializeField] private GameObject worldVisualPrefab;
    [SerializeField, Min(1)] private int maxStack = 100;
    [SerializeField] private string[] tags = System.Array.Empty<string>();
    [SerializeField] private ProcessingRecipeDefinition defaultRecipe;
    [SerializeField, Tooltip("CraftPlan 원본 메타데이터. 채굴 가능 여부나 제작법 유무를 결정하지 않습니다.")]
    private bool raw;

    protected override string CodePrefix => "ITM";
    public override string DisplayName => itemName;
    public string ItemName => itemName;
    public IReadOnlyList<string> Tags => tags;
    public ProcessingRecipeDefinition DefaultRecipe => defaultRecipe;
    public bool Raw => raw;
    public Sprite Icon => icon;
    public GameObject WorldVisualPrefab => worldVisualPrefab;
    public int MaxStack => Mathf.Max(1, maxStack);

    private void OnValidate() => maxStack = Mathf.Max(1, maxStack);

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null) return error;
        if (maxStack < 1) return "최대 스택은 1 이상이어야 합니다.";
        if (defaultRecipe != null && !defaultRecipe.Produces(this))
            return "기본 제작법의 출력 목록에 이 아이템이 없습니다.";
        return null;
    }
}
