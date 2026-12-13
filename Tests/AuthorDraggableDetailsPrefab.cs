// Targeted scene-to-prefab migration. Run once in Edit Mode using Unity Pipeline.
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AuthorDraggableDetailsPrefab
{
    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit Mode required");
        var ui = Object.FindFirstObjectByType<BuildingDetailsUI>(FindObjectsInactive.Include);
        if (ui == null || ui.transform.parent.GetComponent<Canvas>() == null) throw new InvalidOperationException("Expected existing GameUI/BuildingDetails");
        const string path = "Assets/Prefabs/UI/PF_BuildingDetails.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            throw new InvalidOperationException("Prefab already exists; edit it in place instead of regenerating.");
        var data = new SerializedObject(ui);
        var manager = data.FindProperty("placementManager").objectReferenceValue;
        var selector = data.FindProperty("mouseSelector").objectReferenceValue;
        var panel = (RectTransform)data.FindProperty("panel").objectReferenceValue;
        var track = panel.Find("Production/ProgressTrack") as RectTransform;
        if (track == null || panel.Find("Close") == null) throw new InvalidOperationException("Unexpected details hierarchy");
        data.FindProperty("progressTrack").objectReferenceValue = track;
        data.ApplyModifiedPropertiesWithoutUndo();

        var header = new GameObject("DragHeader", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(DraggableUIPanel));
        var rect = (RectTransform)header.transform;
        rect.SetParent(panel, false); rect.SetSiblingIndex(1);
        rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = new Vector2(0, 112); rect.anchoredPosition = Vector2.zero;
        header.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
        var drag = new SerializedObject(header.GetComponent<DraggableUIPanel>());
        drag.FindProperty("panel").objectReferenceValue = panel; drag.ApplyModifiedPropertiesWithoutUndo();

        // Visible authoring state inside Prefab Mode; Awake hides it until a building is selected.
        panel.gameObject.SetActive(true);
        panel.Find("Inventory").gameObject.SetActive(true);
        panel.Find("Production").gameObject.SetActive(false);
        panel.Find("Title").GetComponent<TMP_Text>().text = "건물 정보";
        panel.Find("Subtitle").GetComponent<TMP_Text>().text = "시설 정보";
        panel.Find("MetricCaption").GetComponent<TMP_Text>().text = "인벤토리 / 30칸";
        panel.Find("Metric").GetComponent<TMP_Text>().text = "0";
        panel.Find("Ports").GetComponent<TMP_Text>().text = "입력 -X  →  출력 +X";
        panel.Find("SlotTooltip").GetComponent<TMP_Text>().text = "상단을 드래그하여 창을 이동할 수 있습니다.";
        foreach (var slot in ui.GetComponentsInChildren<InventorySlotUI>(true))
        {
            slot.transform.Find("Symbol").GetComponent<TMP_Text>().text = "-";
            slot.transform.Find("Count").GetComponent<TMP_Text>().text = "";
            slot.transform.Find("Icon").GetComponent<UnityEngine.UI.Image>().enabled = false;
        }
        data.Update();
        data.FindProperty("placementManager").objectReferenceValue = null;
        data.FindProperty("mouseSelector").objectReferenceValue = null;
        data.ApplyModifiedPropertiesWithoutUndo();
        GameObject prefab;
        bool saved;
        try { prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(ui.gameObject, path, InteractionMode.AutomatedAction, out saved); }
        finally
        {
            data.Update();
            data.FindProperty("placementManager").objectReferenceValue = manager;
            data.FindProperty("mouseSelector").objectReferenceValue = selector;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        if (!saved || prefab == null) throw new InvalidOperationException("Prefab save failed");
        // The scene keeps the panel closed in Edit Mode without overriding the prefab's design.
        panel.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(panel.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ui);
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        bool sceneSaved = EditorSceneManager.SaveScene(ui.gameObject.scene);
        return new { prefab = path, saved, sceneSaved, connected = PrefabUtility.IsPartOfPrefabInstance(ui),
            dragHeader = header.name, slots = ui.StorageSlots.Length };
    }
}
