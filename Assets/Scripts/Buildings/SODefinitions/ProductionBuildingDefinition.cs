using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewProductionBuilding", menuName = "Factory/Buildings/Production Building", order = 0)]
public sealed class ProductionBuildingDefinition : BuildingDefinition
{
    [Header("Placement")]
    [SerializeField] private bool requiresResourceNode = true;
    [SerializeField] private ResourceDefinition requiredResource;
    [SerializeField, Tooltip("기본 자원 외에 설치를 허용할 노드. 모두 비우면 기존처럼 제한하지 않습니다.")]
    private ResourceDefinition[] additionalResources = System.Array.Empty<ResourceDefinition>();
    public override BuildingKind Kind => BuildingKind.Production;
    public bool RequiresResourceNode => requiresResourceNode;
    public ResourceDefinition RequiredResource => requiredResource;
    public IReadOnlyList<ResourceDefinition> AdditionalResources => additionalResources;

    public bool SupportsResource(ResourceDefinition resource)
    {
        if (requiredResource == null && additionalResources.Length == 0) return true;
        return resource != null && (resource == requiredResource || System.Array.IndexOf(additionalResources, resource) >= 0);
    }

    // 생산 건물은 자원에서 직접 생산하므로 입력 포트가 없다.
    [Header("Production")]
    [SerializeField] private ProcessingRecipeDefinition[] supportedRecipes = System.Array.Empty<ProcessingRecipeDefinition>();
    [SerializeField] private BuildingPort[] outputPorts = { new(0, 0, GridDirection.East) };
    public override IReadOnlyList<ProcessingRecipeDefinition> SupportedRecipes => supportedRecipes;
    public override IReadOnlyList<BuildingPort> OutputPorts => outputPorts;
    protected override string GetPortCountError() => OutputPorts.Count == 0 ? "채취 건물은 출력이 필요합니다." : null;
}
