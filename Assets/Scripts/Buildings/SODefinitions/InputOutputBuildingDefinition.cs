using System.Collections.Generic;
using UnityEngine;

// 기능 전환 시 비활성 포트의 원본 좌표를 삭제하지 않고 배치와 검사에서 제외한다.
public abstract class InputOutputBuildingDefinition : BuildingDefinition
{
    [Header("Ports")]
    [SerializeField] private BuildingPort[] inputPorts = { new(0, 0, GridDirection.West) };
    [SerializeField] private BuildingPort[] outputPorts = { new(0, 0, GridDirection.East) };

    public virtual bool UsesInputPorts => true;
    public virtual bool UsesOutputPorts => true;
    public override IReadOnlyList<BuildingPort> InputPorts => UsesInputPorts ? inputPorts : System.Array.Empty<BuildingPort>();
    public override IReadOnlyList<BuildingPort> OutputPorts => UsesOutputPorts ? outputPorts : System.Array.Empty<BuildingPort>();
}
