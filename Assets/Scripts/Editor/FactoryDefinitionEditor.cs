using UnityEditor;
using UnityEngine;

// 기본 Inspector로 편집한다. 작성 중인 데이터는 저장을 막지 않고 안내만 표시한다.
[CustomEditor(typeof(FactoryDefinition), true, isFallback = true), CanEditMultipleObjects]
public class FactoryDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        DrawValidation();
    }

    protected void DrawValidation()
    {
        foreach (FactoryDefinition definition in targets)
        {
            string error = definition.GetValidationError();
            if (error != null) EditorGUILayout.HelpBox($"{definition.name}  {error}", MessageType.Warning);
        }
    }
}
