using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BuildingCatalog", menuName = "Factory/Building Catalog")]
public sealed class BuildingCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public BuildingDefinition building;
        public string displayName;
        public Sprite preview;
    }
    [SerializeField] private Entry[] entries = Array.Empty<Entry>();
    public IReadOnlyList<Entry> Entries => entries;
    public string DisplayName(BuildingDefinition building)
    {
        if (building == null) return "비어 있음";
        foreach (Entry entry in entries)
            if (entry != null && entry.building == building && !string.IsNullOrWhiteSpace(entry.displayName)) return entry.displayName;
        return building.BuildingName;
    }
    public Sprite Preview(BuildingDefinition building)
    {
        if (building == null) return null;
        foreach (Entry entry in entries)
            if (entry != null && entry.building == building && entry.preview != null) return entry.preview;
        return building.Icon;
    }
}
