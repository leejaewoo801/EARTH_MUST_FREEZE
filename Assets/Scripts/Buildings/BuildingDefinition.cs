using UnityEngine;

[CreateAssetMenu(
    fileName = "NewBuilding",
    menuName = "Factory/Building Definition")]
public class BuildingDefinition : ScriptableObject
{
    [Header("Basic")]
    [SerializeField] private string buildingName;
    [SerializeField] GameObject buildingPrefab;
    [SerializeField] GameObject previewPrefab;
    [SerializeField] Vector2Int size = Vector2Int.one;

    [Header("Placement")]
    [SerializeField] private bool requiresResourceNode;
    [SerializeField] ResourceDefinition requiredResource;

    [Header("UI")]
    [SerializeField] private Sprite icon;

    public string BuildingName => buildingName;
    public GameObject BuildingPrefab => buildingPrefab;
    public GameObject PreviewPrefab => previewPrefab;
    public Vector2Int Size => size;
    public bool RequiresResourceNode => requiresResourceNode;
    public ResourceDefinition RequiredResource => requiredResource;
    public Sprite Icon => icon;

    private void OnValidate()
    {
        size.x = Mathf.Max(1, size.x);
        size.y = Mathf.Max(1, size.y);
    }
}
