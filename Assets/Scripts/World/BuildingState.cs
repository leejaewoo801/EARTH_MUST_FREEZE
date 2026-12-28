using System.Collections.Generic;
using UnityEngine;

// 건물 한 채의 위치, 포트와 동작 상태. 프리팹은 이 객체를 다시 바인딩한다.
public sealed class BuildingState
{
    public BuildingDefinition Definition { get; }
    public GridPosition Origin { get; internal set; }
    public Vector2Int Size { get; }
    public int RotationSteps { get; }
    internal RegionState Region { get; }
    internal readonly List<GridPosition> Cells = new();
    internal PlacedBuildingPort[] Inputs, Outputs;
    internal MiningState Mining;
    internal ProcessorState Processor;
    internal ContainerState Container;
    internal BeltState Belt;
    internal GridPosition PipeCenter;
    internal int PipeShape, PipeLinks;
    internal bool CargoConnected;
    internal ItemDefinition CargoItem;
    internal bool CargoPaused;
    private int nextOutput;

    internal BuildingState(RegionState region, BuildingDefinition definition, GridPosition origin,
        Vector2Int size, int rotation)
    {
        Region = region;
        Definition = definition;
        Origin = origin;
        Size = size;
        RotationSteps = rotation;
    }

    internal bool AcceptsFrom(GridPosition source)
    {
        foreach (var input in Inputs)
            if (input.AdjacentCell == source) return true;
        return false;
    }

    // 포트 전용 출력과 여러 출구를 순환하는 기존 규칙을 공유한다.
    internal bool TryPushOne(ItemBuffer buffer, bool conveyorOnly = false, int outputIndex = -1)
    {
        if (Time.timeScale == 0 || Outputs.Length == 0 || buffer == null || buffer.IsEmpty ||
            outputIndex < -1 || outputIndex >= Outputs.Length) return false;
        int count = outputIndex >= 0 ? 1 : Outputs.Length;
        for (int offset = 0; offset < count; offset++)
        {
            int i = outputIndex >= 0 ? outputIndex : (nextOutput + offset) % Outputs.Length;
            var port = Outputs[i];
            if (!Region.TryGetBuilding(port.AdjacentCell, out var target) ||
                (conveyorOnly && target.Belt == null) ||
                target.Receive(buffer.Item, 1, port.Cell, Belt != null) == 0) continue;
            buffer.Remove(1);
            nextOutput = (i + 1) % Outputs.Length;
            return true;
        }
        return false;
    }

    internal int Receive(ItemDefinition item, int amount, GridPosition source, bool fromBelt)
    {
        if (item == null || amount <= 0 || !AcceptsFrom(source)) return 0;
        if (Belt != null) return Belt.Receive(item);
        if (Processor != null) return Processor.Receive(item, amount);
        if (Container != null) return Container.Receive(item, amount);
        if (Time.timeScale == 0) return 0;
        if (Definition is LogisticsBuildingDefinition { Type: LogisticsType.CargoInput })
            return CargoConnected && fromBelt ? Region.Warehouse.Add(item, 1) : 0;
        if (Definition is ResearchBuildingDefinition { IsMilestoneFacility: true } && Region.Progress != null)
            return ResearchFacility.Deliver(Region.Progress.SelectedOrder, Region.Warehouse, CargoConnected, item, amount);
        return 0;
    }

    internal void Tick(float deltaTime)
    {
        Mining?.Tick(this, deltaTime);
        Processor?.Tick(deltaTime);
        Container?.Tick(this);
        Belt?.Tick(this, deltaTime);
    }

    internal void DispatchCargo()
    {
        if (CargoItem == null || CargoPaused || !CargoConnected ||
            Definition is not LogisticsBuildingDefinition { Type: LogisticsType.CargoOutput } ||
            Region.Warehouse.AvailableForOutput(CargoItem) == 0) return;
        var port = Outputs[0];
        if (Region.TryGetBuilding(port.AdjacentCell, out var target) && target.Belt != null &&
            target.Receive(CargoItem, 1, port.Cell, false) == 1)
            Region.Warehouse.Remove(CargoItem, 1);
    }
}

// 이동 중인 스택과 구간 내 경과 시간은 모델이 없어도 그대로 진행된다.
internal sealed class BeltState
{
    internal readonly ItemBuffer Buffer;
    private readonly float interval;
    private float elapsed;
    private int receivedFrame = -1;
    internal float Progress => Buffer.IsEmpty ? 0 : elapsed / interval;

    internal BeltState(ItemBuffer buffer, float interval)
    {
        Buffer = buffer;
        this.interval = Mathf.Max(0.01f, interval);
    }

    internal int Receive(ItemDefinition item)
    {
        if (!Buffer.IsEmpty || Buffer.Add(item, 1) == 0) return 0;
        elapsed = 0;
        receivedFrame = Time.frameCount;
        return 1;
    }

    internal void Tick(BuildingState building, float deltaTime)
    {
        if (Buffer.IsEmpty || receivedFrame == Time.frameCount) return;
        elapsed = Mathf.Min(elapsed + deltaTime, interval);
        if (elapsed >= interval && building.TryPushOne(Buffer)) elapsed = 0;
    }
}
