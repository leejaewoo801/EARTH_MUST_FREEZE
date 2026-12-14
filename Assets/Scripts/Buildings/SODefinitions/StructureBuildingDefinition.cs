using UnityEngine;

// 구조물은 공통 배치 데이터만 사용한다.
[CreateAssetMenu(fileName = "NewStructureBuilding", menuName = "Factory/Buildings/Structure Building", order = 6)]
public sealed class StructureBuildingDefinition : BuildingDefinition
{
    public override BuildingKind Kind => BuildingKind.Structure;
    protected override string GetPortCountError() => null;
}
