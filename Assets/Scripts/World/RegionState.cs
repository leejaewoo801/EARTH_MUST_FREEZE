using System.Collections.Generic;
using UnityEngine;

// 지역 씬과 수명이 다른 공장 데이터. 씬의 Transform이나 컴포넌트를 저장하지 않는다.
public sealed class RegionState
{
    public RegionDefinition Definition { get; }
    public string RegionId => Definition?.regionId;
    public bool IsUnlocked { get; internal set; } = true;
    public bool Visited { get; internal set; }
    public Vector3 CameraPosition;
    public Vector2 CameraAngles;
    public float Zoom;
    internal WorldState World { get; }
    internal int Capacity { get; private set; }
    internal MilestoneProgress Progress { get; }
    internal WarehouseInventory Warehouse { get; }
    private readonly Dictionary<GridPosition, BuildingState> occupied = new();
    private readonly List<BuildingState> buildings = new();
    internal readonly Dictionary<GridPosition, ResourceState> Resources = new();
    public IReadOnlyList<BuildingState> Buildings => buildings;
    public bool TryGetBuilding(GridPosition cell, out BuildingState building) => occupied.TryGetValue(cell, out building);

    internal RegionState(RegionDefinition definition, WorldState world, int capacity)
    {
        Definition = definition;
        World = world;
        Capacity = capacity;
        Progress = world.Progress;
        Warehouse = world.Warehouse;
    }

    // 단일 씬과 기존 테스트 그리드도 같은 시뮬레이션을 사용한다.
    internal RegionState(MilestoneProgress progress, WarehouseInventory warehouse)
    {
        Progress = progress;
        Warehouse = warehouse;
    }

    internal void SetCapacity(int value)
    {
        if (Capacity == value) return;
        Capacity = value;
        World.UpdateCapacity();
    }

    internal void Add(BuildingState state)
    {
        buildings.Add(state);
        foreach (var cell in state.Cells) occupied.Add(cell, state);
    }

    internal void Remove(BuildingState state)
    {
        if (state == null || !buildings.Remove(state)) return;
        foreach (var cell in state.Cells) occupied.Remove(cell);
    }

    // 일반 이동과 생산 후 빈 벨트로 출고한다. 한 프레임에 벨트 두 칸을 진행하지 않는다.
    internal void Tick(float deltaTime)
    {
        foreach (var building in buildings) building.Tick(deltaTime);
        foreach (var building in buildings) building.DispatchCargo();
    }
}

// 채굴량은 재방문 때 새로 생성되는 ResourceNode와 분리한다.
public sealed class ResourceState
{
    public ResourceDefinition Definition { get; }
    public bool Infinite { get; }
    public int Remaining { get; private set; }
    public bool HasResources => Infinite || Remaining > 0;

    internal ResourceState(ResourceDefinition definition, bool infinite, int remaining)
    {
        Definition = definition;
        Infinite = infinite;
        Remaining = remaining;
    }

    public bool TryExtract(int amount)
    {
        if (amount <= 0 || (!Infinite && Remaining < amount)) return false;
        if (!Infinite) Remaining -= amount;
        return true;
    }
}
