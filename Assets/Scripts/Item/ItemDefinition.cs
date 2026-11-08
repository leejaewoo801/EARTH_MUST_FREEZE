using UnityEngine;

[CreateAssetMenu(
    fileName = "NewItem",
    menuName = "Factory/Item Definition")]
public class ItemDefinition : ScriptableObject
{
    [SerializeField] private string itemName;
    [SerializeField] private Sprite icon;
    [SerializeField] private GameObject worldVisualPrefab;

    public string ItemName => itemName;
    public Sprite Icon => icon;

    // 컨베이어 위에 표시할 아이템 모델
    public GameObject WorldVisualPrefab => worldVisualPrefab;
}
