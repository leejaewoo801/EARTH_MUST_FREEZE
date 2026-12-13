using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
public class Smelter : ItemReceiver
{
    // 레시피는 설치할 때 정의에서 받고, 진행도와 버퍼는 기계마다 별도로 유지한다.
    private ProcessingRecipeDefinition recipe;
    internal void InitializeRecipe(ProcessingRecipeDefinition definition) => recipe = definition;

    [Header("Buffers")]
    [SerializeField] private ItemBuffer inputBuffer = new();
    [SerializeField] private ItemBuffer outputBuffer = new();

    private BuildingInstance buildingInstance;
    private float processingTimer;

    public ProcessingRecipeDefinition Recipe => recipe;
    public int InputAmount => inputBuffer.Amount;
    public int InputCapacity => recipe != null && recipe.InputItem != null ? recipe.InputItem.MaxStack : 0;
    public int OutputAmount => outputBuffer.Amount;
    public int OutputCapacity => recipe != null && recipe.OutputItem != null ? recipe.OutputItem.MaxStack : 0;

    public float ProcessingRate => recipe != null ? recipe.OutputAmount / Mathf.Max(0.01f, recipe.ProcessingTime) : 0f;

    public float ProcessingProgress
    {
        get
        {
            if (recipe == null)
                return 0f;

            return Mathf.Clamp01(processingTimer / recipe.ProcessingTime);
        }
    }

    private void Awake() => buildingInstance = GetComponent<BuildingInstance>();

    private void Start()
    {
        if (recipe == null || recipe.InputItem == null || recipe.OutputItem == null)
        {
            Debug.LogError("Smelter Recipe가 설정되지 않았습니다.", this);

            enabled = false;
        }
    }

    private void Update()
    {
        // 완성품 전달
        buildingInstance.TryPushOne(outputBuffer);

        if (!CanProcess())
            return;

        processingTimer += Time.deltaTime;

        while (processingTimer >= recipe.ProcessingTime && CanProcess())
        {
            ProcessRecipe();

            processingTimer -= recipe.ProcessingTime;
        }

    }

    // 현재 레시피 실행 가능 여부
    private bool CanProcess()
    {
        if (recipe == null)
            return false;

        if (inputBuffer.Item != recipe.InputItem || inputBuffer.Amount < recipe.InputAmount)
            return false;

        if (!outputBuffer.CanAdd(recipe.OutputItem, recipe.OutputAmount))
            return false;

        return true;
    }

    // 실제 가공 처리
    private void ProcessRecipe()
    {
        inputBuffer.Remove(recipe.InputAmount);

        outputBuffer.Add(recipe.OutputItem, recipe.OutputAmount);
    }

    // 다른 건물로부터 원료 수신
    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (buildingInstance == null || recipe == null || item != recipe.InputItem)
            return 0;

        // 같은 면에 여러 입력부가 있어도 지정된 칸에서만 받는다.
        if (!isActiveAndEnabled || !buildingInstance.AcceptsFrom(sourceCell))
            return 0;

        return inputBuffer.Add(item, amount);
    }
}
