using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 다중 편집 시 선택한 모든 건물에서 사용하는 필드만 함께 편집한다.
[CustomEditor(typeof(BuildingDefinition), true), CanEditMultipleObjects]
public sealed class BuildingDefinitionEditor : FactoryDefinitionEditor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var building = (BuildingDefinition)target;
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
            EditorGUILayout.EnumPopup("건물 분류", building.Kind);
        }

        EditorGUILayout.PropertyField(serializedObject.FindProperty("category"),
            new GUIContent("설비 용도 (기존 분류)", "기존 에셋의 세부 용도입니다. 건물 분류와 포트는 위 클래스가 결정합니다."));
        var hidden = new HashSet<string> { "m_Script", "category", "logisticsType" };
        // 저장 시설은 전용 클래스에서만 생성한다. 일반 물류 메뉴에서 잘못 지정하지 않게 한다.
        if (building is LogisticsBuildingDefinition && building is not StorageBuildingDefinition)
        {
            var type = serializedObject.FindProperty("logisticsType");
            EditorGUI.showMixedValue = type.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var selected = EditorGUILayout.EnumPopup(new GUIContent("물류 기능"), (LogisticsType)type.intValue,
                option => (LogisticsType)option != LogisticsType.Storage, false);
            if (EditorGUI.EndChangeCheck()) type.intValue = (int)(LogisticsType)selected;
            EditorGUI.showMixedValue = false;
        }
        foreach (BuildingDefinition definition in targets)
        {
            if (!definition.LimitWorldCount) hidden.Add("maxWorldCount");
            if (definition is InputOutputBuildingDefinition ports)
            {
                if (!ports.UsesInputPorts) hidden.Add("inputPorts");
                if (!ports.UsesOutputPorts) hidden.Add("outputPorts");
                if (ports is ProcessingBuildingDefinition && !ports.UsesOutputPorts) hidden.Add("recipePerOutput");
            }
            if (definition is LogisticsBuildingDefinition logistics)
            {
                if (!logistics.UsesTransportRate) hidden.Add("baseTransportPerMinute");
                if (!logistics.AddsInventoryCapacity) hidden.Add("addedInventoryCapacity");
                if (!logistics.UsesCargoNetwork)
                    hidden.UnionWith(new[] { "requiresCargoNetwork", "canConnectCargoNetwork", "canRelayCargo" });
            }
            if (definition is StorageBuildingDefinition storage)
            {
                hidden.Add("requiresCargoNetwork");
                if (!storage.IsContainer) hidden.UnionWith(new[] { "capacity", "maxItemsPerSlot" });
            }
            if (definition is InfrastructureBuildingDefinition facility && !facility.IsStabilizer)
                hidden.UnionWith(new[] { "consumedItem", "stabilizationLevels", "consumptionIntervalSeconds",
                    "maxEmergencySeconds", "recoveryRatio", "relatedResearch" });
        }
        var property = serializedObject.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (hidden.Contains(property.name)) continue;
            if (property.name == "recipe")
                EditorGUILayout.PropertyField(property, new GUIContent("추천 제작법", property.tooltip));
            else
                EditorGUILayout.PropertyField(property, true);
        }
        serializedObject.ApplyModifiedProperties();
        DrawValidation();
        if (building is StorageBuildingDefinition { IsContainer: false })
            EditorGUILayout.HelpBox("통합 인벤토리 확장 시설은 화물망 연결이 필수이며 컨베이어 포트가 없습니다.", MessageType.Info);
        if (building.UsesConveyorPath)
            EditorGUILayout.HelpBox("컨베이어는 제작법 없이 경로에 따라 포트가 꺾입니다.", MessageType.Info);
    }
}
