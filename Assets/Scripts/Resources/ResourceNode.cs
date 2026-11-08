using UnityEngine;

public class ResourceNode : MonoBehaviour
{
    [Header("Resource")]
    [SerializeField] private ResourceDefinition definition;
    [SerializeField] bool infinite = true;
    [SerializeField] int remainingAmount = 100;

    private GridSystem gridSystem;
    private GridPosition gridPosition;

    private bool hasGridPosition;
    private bool isRegistered;

    public ResourceDefinition Definition => definition;
    public bool HasResources => infinite || remainingAmount > 0;

    // ResourcePatch가 생성 직후 호출
    public void Initialize(GridSystem grid, GridPosition position)
    {
        gridSystem = grid;
        gridPosition = position;

        hasGridPosition = true;
    }

    private void Start()
    {
        if (gridSystem == null)
        {
            gridSystem = FindAnyObjectByType<GridSystem>();
        }
    
        if (gridSystem == null || definition == null || definition.ExtractedItem == null)
        {
            Debug.LogError("ResourceNode 설정이 누락되었습니다.", this);

            enabled = false;
            return;
        }

        // 직접 배치한 경우 Transform에서 그리드 위치 계산
        if (!hasGridPosition)
            gridPosition = gridSystem.GetGridPosition(transform.position);
    
        if (!gridSystem.TryRegisterResourceNode(this, gridPosition))
        {
            Debug.LogError($"광맥 등록 실패: {gridPosition}", this);

            enabled = false;
            return;
        }

        isRegistered = true;

        // 셀 중앙으로 스냅
        transform.position = gridSystem.GetCellCenterWorldPosition(gridPosition);
    }

    // 광맥에서 자원 추출
    public bool TryExtract(int amount)
    {
        if (!isRegistered || amount <= 0)
            return false;

        if (!infinite && remainingAmount < amount)
            return false;

        if (!infinite)
            remainingAmount -= amount;

        return true;
    }

    private void OnValidate()
    {
        remainingAmount = Mathf.Max(0, remainingAmount);
    }

    private void OnDestroy()
    {
        if (isRegistered && gridSystem != null)
            gridSystem.UnregisterResourceNode(this);
    }
}
