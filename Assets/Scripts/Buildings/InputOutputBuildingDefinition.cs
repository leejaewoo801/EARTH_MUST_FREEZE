using System.Collections.Generic;
using UnityEngine;

// 가공과 저장 건물은 입력과 출력을 서로 독립적인 배열로 편집한다.
public abstract class InputOutputBuildingDefinition : BuildingDefinition
{
    [Header("Ports")]
    [SerializeField] private BuildingPort[] inputPorts = { new(0, 0, GridDirection.West) };
    [SerializeField] private BuildingPort[] outputPorts = { new(0, 0, GridDirection.East) };

    public override IReadOnlyList<BuildingPort> InputPorts => inputPorts;
    public override IReadOnlyList<BuildingPort> OutputPorts => outputPorts;
}
