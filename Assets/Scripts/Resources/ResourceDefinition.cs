using UnityEngine;

[CreateAssetMenu(
    fileName = "NewResource",
    menuName = "Factory/Resource Definition")]
public class ResourceDefinition : ScriptableObject
{
    [SerializeField] private string resourceName;
    [SerializeField] private ItemDefinition extractedItem;

    public string ResourceName => resourceName;
    public ItemDefinition ExtractedItem => extractedItem;
}
