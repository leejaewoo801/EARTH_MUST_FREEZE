using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PolishBuildingCatalogUI
{
    public static object Run()
    {
        string[] paths = { "Assets/Prefabs/UI/PF_HotbarSlot.prefab", "Assets/Prefabs/UI/PF_BuildingCatalogEntry.prefab", "Assets/Prefabs/UI/PF_BuildingCatalog.prefab" };
        foreach (string path in paths)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                UnityEngine.UI.Image preview;
                if (root.TryGetComponent(out HotbarSlotUI slot))
                {
                    var data = new SerializedObject(slot);
                    preview = (UnityEngine.UI.Image)data.FindProperty("iconImage").objectReferenceValue;
                    var backdrop = (UnityEngine.UI.Image)data.FindProperty("backgroundImage").objectReferenceValue;
                    if (backdrop.gameObject != root)
                    {
                        backdrop.rectTransform.anchorMin = Vector2.zero; backdrop.rectTransform.anchorMax = Vector2.one;
                        backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;
                    }
                }
                else if (root.TryGetComponent(out BuildingCatalogEntryUI entry))
                    preview = (UnityEngine.UI.Image)new SerializedObject(entry).FindProperty("preview").objectReferenceValue;
                else
                    preview = (UnityEngine.UI.Image)new SerializedObject(root.GetComponent<BuildingCatalogUI>()).FindProperty("dragImage").objectReferenceValue;
                var rect = preview.rectTransform;
                Vector2 oldPivot = rect.pivot;
                rect.anchoredPosition += Vector2.Scale(new Vector2(0.5f, 0.5f) - oldPivot, rect.sizeDelta);
                rect.pivot = new Vector2(0.5f, 0.5f);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.SaveScene(scene);
        return new { prefabsUpdated = paths.Length, sceneSaved = !scene.isDirty };
    }
}
