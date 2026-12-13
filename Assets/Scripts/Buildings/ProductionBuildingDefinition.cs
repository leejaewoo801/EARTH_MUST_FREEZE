using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewProductionBuilding", menuName = "Buildings/Production Building", order = 0)]
public sealed class ProductionBuildingDefinition : BuildingDefinition
{
    [Header("Placement")]
    [SerializeField] private bool requiresResourceNode = true;
    [SerializeField] private ResourceDefinition requiredResource;
    public bool RequiresResourceNode => requiresResourceNode;
    public ResourceDefinition RequiredResource => requiredResource;

    // 생산 건물은 자원에서 직접 생산하므로 입력 포트가 없다.
    [Header("Production")]
    [SerializeField, Min(0.01f)] private float extractionInterval = 1f;
    [SerializeField] private BuildingPort[] outputPorts = { new(0, 0, GridDirection.East) };
    public float ExtractionInterval => Mathf.Max(0.01f, extractionInterval);
    public override IReadOnlyList<BuildingPort> OutputPorts => outputPorts;
}
