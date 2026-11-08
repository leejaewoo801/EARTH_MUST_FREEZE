using UnityEngine;

public class ResourcePatch : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridSystem gridSystem;
    [SerializeField] private ResourceNode resourcePrefab;

    [Header("Patch")]
    [SerializeField] private Vector2Int gridOrigin;
    [SerializeField] private int width = 3;
    [SerializeField] private int height = 3;

    private void Awake()
    {
        if (gridSystem == null)
            gridSystem = FindAnyObjectByType<GridSystem>();

        if (gridSystem == null || resourcePrefab == null)
        {
            Debug.LogError("ResourcePatch 설정이 누락되었습니다.", this);
            return;
        }

        GeneratePatch();
    }

    // 지정된 영역을 1x1 ResourceNode로 채움.
    private void GeneratePatch()
    {
        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < height; z++)
            {
                GridPosition position = new GridPosition(gridOrigin.x + x, gridOrigin.y + z);

                if (!gridSystem.IsValidGridPosition(position))
                    continue;

                ResourceNode node = Instantiate(resourcePrefab, transform);

                node.Initialize(gridSystem, position);
            }
        }
    }

    private void OnValidate()
    {
        width = Mathf.Max(1, width);
        height = Mathf.Max(1, height);
    }
}
