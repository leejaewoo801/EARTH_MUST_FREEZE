// Unity Pipeline 편집 모드에서 Run(원본 craftplan 경로)으로 저장된 정의를 대조한다.
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public static class ProgressionVerification
{
    public static object Run(string path)
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서 실행하세요.");
        var source = JObject.Parse(File.ReadAllText(path));
        var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/ScriptableObjects/ProgressionCatalog.asset");
        int checks = 0;
        void Check(bool valid, string message)
        {
            if (!valid) throw new Exception(message);
            checks++;
        }

        Check(catalog != null && catalog.MilestoneFacility.IsMilestoneFacility, "중앙 기술 개발 센터");
        Check(catalog.GetTierName(TechnologyTier.Tier0) == (string)source["catalog"]["initialTierName"], "초기 티어");
        var milestones = catalog.Milestones.ToDictionary(m => m.CraftPlanUuid);
        Check(milestones.Count == source["milestones"].Count(), "마일스톤 수");
        Check(catalog.Milestones.SequenceEqual(catalog.Milestones.OrderBy(m => m.Tier).ThenBy(m => m.SubTier)), "표시 순서");
        foreach (var row in source["milestones"])
        {
            var m = milestones[(string)row["id"]];
            string name = m.DisplayName;
            Check(m.GetValidationError() == null && !FactoryDefinitionValidation.HasCycle(m, new(), new()), name);
            Check(name == (string)row["name"] && m.Description == (string)row["description"] &&
                (int)m.Tier == (int)row["tier"] && m.Parent?.CraftPlanUuid == (string)row["parentId"], name);
            if (row["subTier"] != null) Check(m.SubTier == (int)row["subTier"], name);
            else if (m.Description.StartsWith("T")) Check(m.Description.StartsWith($"T{(int)m.Tier}-{m.SubTier}."), name);
            else Check(m.IsTierEntry && catalog.GetTierName(m.Tier) == name, name);
            Check(m.Prerequisites.Select(p => p.CraftPlanUuid).SequenceEqual(row["prerequisites"].Values<string>()), name);
            if (!m.IsTierEntry)
            {
                var unlocks = catalog.GetUnlocks(m);
                string[] Names(string group) => source[group].Where(e => (string)e["unlockTierId"] == m.CraftPlanUuid)
                    .Select(e => (string)e["name"]).ToArray();
                Check(unlocks != null && unlocks.Items.SequenceEqual(Names("items")) &&
                    unlocks.Buildings.SequenceEqual(Names("buildings")) &&
                    unlocks.Recipes.SequenceEqual(Names("recipes")), name + " 메뉴 해금 목록");
            }
            Check(m.Requirements.Count == row["requirements"].Count() && m.UnlockedByDefault == (m.Requirements.Count == 0), name);
            var type = m.Description.Contains("누적 생산량") ? MilestoneRequirementType.CumulativeProduction :
                m.Description.Contains("최초 생산") ? MilestoneRequirementType.FirstProduction : MilestoneRequirementType.Delivery;
            for (int i = 0; i < m.Requirements.Count; i++)
            {
                var actual = m.Requirements[i];
                var expected = row["requirements"][i];
                Check(actual.Item.CraftPlanUuid == (string)expected["itemId"] &&
                    actual.Amount == (int)expected["amount"] && actual.Type == type, $"{name} 조건 {i}");
            }
        }

        var buildings = source["buildings"].ToDictionary(row => (string)row["id"]);
        foreach (string guid in AssetDatabase.FindAssets("t:BuildingDefinition", new[] { "Assets/ScriptableObjects/Buildings" }))
        {
            var building = AssetDatabase.LoadAssetAtPath<BuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            var row = buildings[building.CraftPlanUuid];
            var expected = milestones[(string)row["unlockTierId"]];
            Check(building.ID == (string)row["code"] && building.UnlockMilestone == expected &&
                building.Tier == expected.Tier, building.ID + " 건물 해금 마일스톤");
        }

        Check(catalog.Research.Count == source["research"].Count(), "연구 수");
        for (int i = 0; i < catalog.Research.Count; i++)
        {
            var r = catalog.Research[i];
            var row = source["research"][i];
            Check(r.GetValidationError() == null && r.ID == (string)row["code"] && r.CraftPlanUuid == (string)row["id"] &&
                r.DisplayName == (string)row["name"] && r.Description == (string)row["description"], r.ID);
            var category = typeof(ResearchCategory).GetField(r.Category.ToString());
            Check(((InspectorNameAttribute)Attribute.GetCustomAttribute(category, typeof(InspectorNameAttribute))).displayName
                == (string)row["category"], r.ID);
            Check(r.ResearchBuilding.CraftPlanUuid == (string)row["researchBuildingId"] &&
                r.TargetBuildings.Select(b => b.CraftPlanUuid).SequenceEqual(row["targetBuildingIds"].Values<string>()), r.ID);
            Check(r.Levels.Count == row["levels"].Count(), r.ID);
            foreach (var level in r.Levels)
            {
                var data = row["levels"][level.Level];
                string label = $"{r.ID} Lv.{level.Level}";
                Check(level.Level == (int)data["level"] && level.UnlockMilestone?.CraftPlanUuid == (string)data["unlockTierId"] &&
                    level.Tier == (level.UnlockMilestone?.Tier ?? TechnologyTier.Tier0), label);
                Check(level.Requirements.Select(q => (q.Item.CraftPlanUuid, q.Amount)).SequenceEqual(
                    data["requirements"].Select(q => ((string)q["itemId"], (int)q["amount"]))), label + " 재료");
                Check(level.Effects.Select(e => (e.Type.ToString(), e.Value)).SequenceEqual(
                    data["effects"].Select(e => ((string)e["type"], (float)e["value"]))), label + " 효과");
            }
        }
        return new { passed = true, checks, milestones = milestones.Count, research = catalog.Research.Count,
            levels = catalog.Research.Sum(r => r.Levels.Count) };
    }
}
