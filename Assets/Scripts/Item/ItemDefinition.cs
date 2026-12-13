using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory/Item Definition")]
public class ItemDefinition : FactoryDefinition
{
    // 비어 있던 분류를 원재료로 간주하지 않는다.
    [SerializeField] private ItemCategory category = ItemCategory.Unassigned;
    public ItemCategory Category => category;

    [Header("Item")]
    [SerializeField] private string itemName;
    [SerializeField] private Sprite icon;
    [SerializeField] private GameObject worldVisualPrefab;
    [SerializeField, Min(1)] private int maxStack = 100;

    public string ItemName => itemName;
    public Sprite Icon => icon;
    public GameObject WorldVisualPrefab => worldVisualPrefab;
    public int MaxStack => Mathf.Max(1, maxStack);

    private void OnValidate() => maxStack = Mathf.Max(1, maxStack);
}
