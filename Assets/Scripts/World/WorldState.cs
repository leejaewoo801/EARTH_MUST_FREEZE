using System.Collections.Generic;

// GameCore 한 세션의 진행도와 통합 창고. 지역을 떠나도 참조가 바뀌지 않는다.
public sealed class WorldState
{
    private readonly Dictionary<string, RegionState> regions = new();
    public IEnumerable<RegionState> Regions => regions.Values;
    public RegionState Current { get; internal set; }
    public string CurrentRegionId => Current?.RegionId;
    public WarehouseInventory Warehouse { get; } = new();
    public MilestoneProgress Progress { get; }

    public WorldState(ProgressionCatalog catalog, IEnumerable<RegionDefinition> definitions, int baseCapacity)
    {
        if (catalog != null) Progress = new MilestoneProgress(catalog);
        foreach (var definition in definitions)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.regionId) ||
                regions.ContainsKey(definition.regionId))
            {
                UnityEngine.Debug.LogWarning("비어 있거나 중복된 지역 ID를 건너뜁니다.", definition);
                continue;
            }
            regions.Add(definition.regionId, new RegionState(definition, this, baseCapacity));
        }
        UpdateCapacity();
    }

    public bool TryGetRegion(string id, out RegionState region) => regions.TryGetValue(id ?? "", out region);

    // 개방된 각 지역의 엘리베이터와 연결된 저장소를 한 번씩만 합산한다.
    internal void UpdateCapacity()
    {
        int capacity = 0;
        foreach (var region in regions.Values)
            if (region.IsUnlocked) capacity += region.Capacity;
        Warehouse.SetCapacity(capacity);
    }

    internal int Count(BuildingDefinition definition)
    {
        int count = 0;
        foreach (var region in regions.Values)
            foreach (var building in region.Buildings)
                if (building.Definition == definition) count++;
        return count;
    }

    internal void Tick(float deltaTime)
    {
        if (deltaTime <= 0) return;
        foreach (var region in regions.Values)
            if (region.Visited) region.Tick(deltaTime);
    }
}
