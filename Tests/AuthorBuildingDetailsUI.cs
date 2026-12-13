// Editor authoring helper, run through Unity Pipeline; deliberately outside runtime Assets.
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class AuthorBuildingDetailsUI
{
    private static TMP_FontAsset font;
    private static BuildingDetailsUI controller;
    private static readonly Color Panel = new(0.055f, 0.09f, 0.12f, 0.98f);
    private static readonly Color Card = new(0.09f, 0.15f, 0.19f);
    private static readonly Color Text = new(0.90f, 0.96f, 0.96f);
    private static readonly Color Muted = new(0.61f, 0.74f, 0.78f);
    private static readonly Color Accent = new(0.40f, 0.88f, 0.78f);

    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Author UI in Edit Mode.");
        GameObject canvas = GameObject.Find("GameUI");
        if (canvas == null) throw new InvalidOperationException("MainScene GameUI canvas is required.");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/NanumGothic SDF.asset");
        if (font == null) throw new InvalidOperationException("Existing Korean font is required.");
        Transform previous = canvas.transform.Find("BuildingDetails");
        if (previous != null && PrefabUtility.IsPartOfPrefabInstance(previous))
            throw new InvalidOperationException("Edit Assets/Prefabs/UI/PF_BuildingDetails.prefab in place; do not regenerate the connected UI.");
        if (previous != null) Object.DestroyImmediate(previous.gameObject);
        var root = Rect("BuildingDetails", canvas.transform, 0, 0, 0, 0);
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
        controller = root.gameObject.AddComponent<BuildingDetailsUI>();
        Set(controller, "placementManager", Object.FindFirstObjectByType<BuildingPlacementManager>());
        Set(controller, "mouseSelector", Object.FindFirstObjectByType<GridMouseSelector>());
        const string materialPath = "Assets/Materials/UI/BuildingSelectionOutline.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/BuildingSelectionOutline.shader");
            if (shader == null) throw new InvalidOperationException("Selection shader is missing.");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        Set(controller, "outlineMaterial", material);
        var panel = Rect("DetailsPanel", root, 24, 0, 700, 564);
        panel.anchorMin = panel.anchorMax = new Vector2(0, 0.5f);
        panel.pivot = new Vector2(0, 0.5f);
        var backdrop = panel.gameObject.AddComponent<UnityEngine.UI.Image>();
        backdrop.color = Panel;
        var shadow = panel.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.35f); shadow.effectDistance = new Vector2(6, -8);
        Set(controller, "panel", panel);
        var accent = Image("Accent", panel, 0, 0, 4, 0, Accent);
        accent.raycastTarget = false;
        accent.rectTransform.anchorMin = Vector2.zero; accent.rectTransform.anchorMax = new Vector2(0, 1);
        Set(controller, "subtitle", Label("Subtitle", panel, 32, 24, 550, 24, 18, Muted));
        Set(controller, "title", Label("Title", panel, 32, 56, 550, 48, 32, Text, true));
        var closeImage = Image("Close", panel, 620, 24, 48, 48, Card);
        var close = closeImage.gameObject.AddComponent<UnityEngine.UI.Button>();
        var colors = close.colors;
        colors.normalColor = Color.white; colors.highlightedColor = new Color(1.5f, 1.6f, 1.6f);
        colors.selectedColor = colors.highlightedColor; colors.pressedColor = Accent;
        colors.fadeDuration = 0.12f; close.colors = colors;
        close.navigation = new Navigation { mode = Navigation.Mode.None };
        Label("CloseMark", close.transform, 0, 0, 48, 48, 24, Text, false, TextAlignmentOptions.Center).text = "X";
        Set(controller, "closeButton", close);
        Set(controller, "metricCaption", Label("MetricCaption", panel, 32, 128, 390, 28, 18, Muted));
        Set(controller, "metric", Label("Metric", panel, 32, 160, 400, 56, 48, Accent, true));
        Set(controller, "ports", Label("Ports", panel, 32, 224, 636, 28, 18, Muted));
        var production = Rect("Production", panel, 32, 280, 636, 136);
        Set(controller, "productionGroup", production.gameObject);
        var input = Image("InputBuffer", production, 0, 0, 306, 120, Card).rectTransform;
        Set(controller, "inputGroup", input.gameObject);
        var inputSlot = Slot("InputSlot", input, 12, 16, 64, 88);
        Label("InputCaption", input, 92, 12, 202, 24, 18, Muted).text = "입력 보관";
        Set(controller, "inputName", Label("InputName", input, 92, 40, 202, 30, 24, Text));
        Set(controller, "inputCount", Label("InputCount", input, 92, 76, 202, 28, 24, Accent, true));
        Set(controller, "inputSlot", inputSlot);
        var output = Image("OutputBuffer", production, 330, 0, 306, 120, Card).rectTransform;
        Set(controller, "outputSlot", Slot("OutputSlot", output, 12, 16, 64, 88));
        Set(controller, "outputCaption", Label("OutputCaption", output, 92, 12, 202, 24, 18, Muted));
        Set(controller, "outputName", Label("OutputName", output, 92, 40, 202, 30, 24, Text));
        Set(controller, "outputCount", Label("OutputCount", output, 92, 76, 202, 28, 24, Accent, true));
        Image("ProgressTrack", production, 0, 132, 636, 4, Card).raycastTarget = false;
        var progress = Image("Progress", production, 0, 132, 636, 4, Accent);
        progress.type = UnityEngine.UI.Image.Type.Simple;
        progress.fillAmount = 0;
        progress.raycastTarget = false;
        Set(controller, "progress", progress);
        var inventory = Rect("Inventory", panel, 32, 280, 636, 208);
        var layout = inventory.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(60, 64); layout.spacing = new Vector2(4, 8);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount; layout.constraintCount = 10;
        layout.startCorner = GridLayoutGroup.Corner.UpperLeft; layout.startAxis = GridLayoutGroup.Axis.Horizontal;
        layout.childAlignment = TextAnchor.UpperLeft;
        var slots = new InventorySlotUI[30];
        for (int i = 0; i < slots.Length; i++) slots[i] = Slot($"Slot{i + 1:00}", inventory, 0, 0, 60, 64);
        Set(controller, "storageSlots", slots);
        Set(controller, "storageGroup", inventory.gameObject);
        var tooltip = Label("SlotTooltip", panel, 32, 0, 636, 28, 18, Muted);
        tooltip.rectTransform.anchorMin = tooltip.rectTransform.anchorMax = new Vector2(0, 0);
        tooltip.rectTransform.pivot = new Vector2(0, 0);
        tooltip.rectTransform.anchoredPosition = new Vector2(32, 24);
        Set(controller, "tooltip", tooltip);
        Transform monitor = canvas.transform.Find("ProductionMonitorPanel");
        if (monitor != null) monitor.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(canvas.scene);
        bool saved = EditorSceneManager.SaveScene(canvas.scene);
        return new { saved, scene = canvas.scene.path, slots = slots.Length, columns = layout.constraintCount,
            font = font.name, shader = material.shader.name };
    }

    private static InventorySlotUI Slot(string name, Transform parent, float x, float y, float w, float h)
    {
        var background = Image(name, parent, x, y, w, h, Card);
        var slot = background.gameObject.AddComponent<InventorySlotUI>();
        Set(slot, "background", background); Set(slot, "owner", controller);
        var icon = Image("Icon", background.transform, (w - 28) / 2, 8, 28, 28, Color.white);
        icon.preserveAspect = true; icon.raycastTarget = false;
        Set(slot, "icon", icon);
        var symbol = Label("Symbol", background.transform, 4, 8, w - 8, 28, 18, Text, true, TextAlignmentOptions.Center);
        symbol.enableAutoSizing = true; symbol.fontSizeMin = 14; symbol.fontSizeMax = 18;
        Set(slot, "itemLabel", symbol);
        var count = Label("Count", background.transform, 4, h - 26, w - 8, 22, 18, Text, true, TextAlignmentOptions.Center);
        Set(slot, "countLabel", count);
        return slot;
    }
    private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(width, height); return r;
    }
    private static UnityEngine.UI.Image Image(string name, Transform parent, float x, float y, float w, float h, Color color)
    {
        var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = color; return image;
    }
    private static TMP_Text Label(string name, Transform parent, float x, float y, float w, float h, float size, Color color,
        bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var label = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.fontSize = size; label.color = color;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.alignment = alignment; label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Truncate; label.raycastTarget = false;
        return label;
    }
    private static void Set(Object target, string field, Object value)
    {
        var data = new SerializedObject(target); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Set(Object target, string field, InventorySlotUI[] value)
    {
        var data = new SerializedObject(target); var array = data.FindProperty(field); array.arraySize = value.Length;
        for (int i = 0; i < value.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = value[i];
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
