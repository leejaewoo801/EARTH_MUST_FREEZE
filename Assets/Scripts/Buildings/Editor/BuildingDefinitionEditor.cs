using UnityEditor;
using UnityEngine;

// 기본 직렬화 UI는 유지하고 잘못된 칸과 방향만 편집 시점에 알려 준다.
[CustomEditor(typeof(BuildingDefinition), true), CanEditMultipleObjects]
public sealed class BuildingDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        foreach (BuildingDefinition definition in targets)
        {
            if (!definition.TryValidatePorts(out string error))
                EditorGUILayout.HelpBox($"{definition.name}  {error}", MessageType.Error);
            else if (definition.BuildingPrefab != null && definition.BuildingPrefab.TryGetComponent<Conveyor>(out _))
                EditorGUILayout.HelpBox("컨베이어는 레시피 없이 경로에 따라 포트가 꺾입니다.", MessageType.Info);
        }
    }
}
