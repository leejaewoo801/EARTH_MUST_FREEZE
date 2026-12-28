using UnityEngine;

// 지역의 고정 설정. 원점은 가장 작은 셀의 X/Z 좌표다.
[CreateAssetMenu(menuName = "Factory/Region", fileName = "RD_NewRegion")]
public sealed class RegionDefinition : ScriptableObject
{
    public string regionId;
    public string regionName;
    [TextArea] public string description;
    public string sceneName;
    public Vector2Int gridSize = new(100, 100);
    public Vector2Int gridOrigin = new(-50, -50);
    [Min(0.01f)] public float cellSize = 1;
    [Range(0, 6)] public int hazardLevel;
    public Sprite regionIcon;
    [Tooltip("추후 최초 개방 시 한 번 납품할 방호복과 수량")]
    public ItemAmount[] unlockRequirements;
    public GridPosition elevatorPosition;

    public bool ValidGrid => gridSize.x > 0 && gridSize.y > 0 && cellSize > 0;
}
