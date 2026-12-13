using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
public class Extractor : MonoBehaviour
{
    // 고정 주기는 정의에서 복사하고 타이머와 생산물은 이 인스턴스만 관리한다.
    private float extractionInterval = 1f;
    internal void InitializeProduction(float interval) => extractionInterval = Mathf.Max(0.01f, interval);

    [Header("Output")]
    [SerializeField] private ItemBuffer outputBuffer = new();

    private BuildingInstance buildingInstance;
    private ResourceNode sourceNode;
    private ItemDefinition outputItem;

    private float timer;

    public ItemDefinition OutputItem => outputItem;
    public int StoredAmount => outputBuffer.Amount;
    public int OutputCapacity => outputItem != null ? outputItem.MaxStack : 0;

    public float ExtractionRate => 1f / Mathf.Max(0.01f, extractionInterval);
    public ResourceDefinition ExtractedResource => sourceNode != null ? sourceNode.Definition : null;

    private void Start()
    {
        buildingInstance = GetComponent<BuildingInstance>();

        sourceNode = buildingInstance.ResourceNode;

        if (sourceNode == null || sourceNode.Definition == null)
        {
            Debug.LogError("채굴기에 연결된 광맥이 없습니다.", this);

            enabled = false;
            return;
        }

        outputItem = sourceNode.Definition.ExtractedItem;
    }

    private void Update()
    {
        // 먼저 앞 건물로 아이템 전달 시도
        buildingInstance.TryPushOne(outputBuffer);

        if (sourceNode == null || !sourceNode.HasResources || outputBuffer.IsFull)
            return;

        timer += Time.deltaTime;

        while (timer >= extractionInterval && outputBuffer.CanAdd(outputItem, 1))
        {
            if (!sourceNode.TryExtract(1))
                break;

            outputBuffer.Add(outputItem, 1);

            timer -= extractionInterval;
        }
    }
}
