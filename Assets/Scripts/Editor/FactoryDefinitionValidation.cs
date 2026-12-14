using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 다른 에셋을 읽어야 하는 검사는 Inspector 갱신이나 역직렬화 중에 실행하지 않는다.
public static class FactoryDefinitionValidation
{
    [MenuItem("Tools/Factory/Validate Definitions")]
    public static void ValidateAll()
    {
        var codes = new Dictionary<string, FactoryDefinition>();
        var uuids = new Dictionary<Guid, FactoryDefinition>();
        var finished = new HashSet<MilestoneDefinition>();
        var path = new HashSet<MilestoneDefinition>();
        int checkedCount = 0, warnings = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:FactoryDefinition", new[] { "Assets" }))
        {
            var definition = AssetDatabase.LoadAssetAtPath<FactoryDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (definition == null) continue;
            checkedCount++;
            void Warn(string message)
            {
                Debug.LogWarning($"{definition.name}  {message}", definition);
                warnings++;
            }

            string error = definition.GetValidationError();
            if (error != null) Warn(error);
            if (!string.IsNullOrEmpty(definition.ID) && !codes.TryAdd(definition.ID, definition))
                Warn($"ID {definition.ID} 중복 ({codes[definition.ID].name})");
            if (Guid.TryParse(definition.CraftPlanUuid, out var uuid) && !uuids.TryAdd(uuid, definition))
                Warn($"CraftPlan UUID 중복 ({uuids[uuid].name})");
            if (definition is MilestoneDefinition milestone && HasCycle(milestone, path, finished))
                Warn("상위 또는 선행 마일스톤의 순환 참조가 있습니다.");
        }
        Debug.Log($"정의 {checkedCount}개 검사 완료, 경고 {warnings}개");
    }

    // 상위·선행 참조를 따라가며 현재 탐색 경로에 다시 들어오는지 확인한다.
    public static bool HasCycle(MilestoneDefinition milestone, HashSet<MilestoneDefinition> path,
        HashSet<MilestoneDefinition> finished)
    {
        if (milestone == null || finished.Contains(milestone)) return false;
        if (!path.Add(milestone)) return true;
        bool cycle = HasCycle(milestone.Parent, path, finished);
        foreach (var prerequisite in milestone.Prerequisites)
            cycle |= HasCycle(prerequisite, path, finished);
        path.Remove(milestone);
        if (!cycle) finished.Add(milestone);
        return cycle;
    }
}
