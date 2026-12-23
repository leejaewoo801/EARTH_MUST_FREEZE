using System;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class AuthorBuildingCatalogUI
{
    private static TMP_FontAsset font;
    private static readonly Color Panel = new(0.055f, 0.09f, 0.12f, 0.98f);
    private static readonly Color Card = new(0.09f, 0.15f, 0.19f);
    private static readonly Color Text = new(0.90f, 0.96f, 0.96f);
    private static readonly Color Muted = new(0.61f, 0.74f, 0.78f);
    private static readonly Color Accent = new(0.40f, 0.88f, 0.78f);

    public static async Task<object> Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit Mode required");
        var canvas = GameObject.Find("GameUI");
        if (canvas == null || canvas.transform.Find("BuildingCatalog") != null) throw new InvalidOperationException("Expected GameUI without catalog");
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/NanumGothic SDF.asset");
        var manager = Object.FindFirstObjectByType<BuildingPlacementManager>();
        var bar = Object.FindFirstObjectByType<HotbarUI>();
        const string catalogPath = "Assets/ScriptableObjects/UI/BuildingCatalog.asset";
        Directory.CreateDirectory("Assets/ScriptableObjects/UI");
        Directory.CreateDirectory("Assets/UI/BuildingPreviews"); AssetDatabase.Refresh();
        var catalog = AssetDatabase.LoadAssetAtPath<BuildingCatalog>(catalogPath);
        if (catalog == null) { catalog = ScriptableObject.CreateInstance<BuildingCatalog>(); AssetDatabase.CreateAsset(catalog, catalogPath); }
        string[] kinds = { "Miner", "MetalSeparatorMk1", "Conveyor", "Container", "MetalProcessor", "ComponentAssembler" };
        var catalogData = new SerializedObject(catalog); var entries = catalogData.FindProperty("entries"); entries.arraySize = kinds.Length;
        for (int i = 0; i < kinds.Length; i++)
        {
            var definition = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_" + kinds[i] + ".asset");
            Texture2D preview = null;
            for (int attempt = 0; attempt < 60 && preview == null; attempt++)
            {
                preview = AssetPreview.GetAssetPreview(definition.BuildingPrefab);
                if (preview == null) { EditorApplication.QueuePlayerLoopUpdate(); await Task.Delay(100); }
            }
            if (preview == null) throw new InvalidOperationException("Preview unavailable for " + kinds[i]);
            string imagePath = "Assets/UI/BuildingPreviews/" + kinds[i] + ".png";
            WritePreview(preview, imagePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var entry = entries.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("building").objectReferenceValue = definition;
            entry.FindPropertyRelative("displayName").stringValue = string.Empty;
            entry.FindPropertyRelative("preview").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
        }
        catalogData.ApplyModifiedPropertiesWithoutUndo();
        var managerData = new SerializedObject(manager); var bindings = managerData.FindProperty("hotbar");
        int oldCount = bindings.arraySize; bindings.arraySize = 10;
        for (int i = 0; i < 10; i++)
        {
            bindings.GetArrayElementAtIndex(i).FindPropertyRelative("key").intValue = (int)BuildingPlacementManager.HotbarKey(i);
            if (i < kinds.Length)
                bindings.GetArrayElementAtIndex(i).FindPropertyRelative("building").objectReferenceValue = catalog.Entries[i].building;
            else if (i >= oldCount) bindings.GetArrayElementAtIndex(i).FindPropertyRelative("building").objectReferenceValue = null;
        }
        managerData.ApplyModifiedPropertiesWithoutUndo();
        StyleHotbarPrefab();
        Set(bar, "placementManager", manager); Set(bar, "slotParent", bar.transform); Set(bar, "catalog", catalog);
        var barRect = (RectTransform)bar.transform;
        barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 0); barRect.pivot = new Vector2(0.5f, 0); barRect.anchoredPosition = new Vector2(0, 24);
        var barLayout = bar.GetComponent<HorizontalLayoutGroup>();
        barLayout.padding = new RectOffset(12, 12, 12, 12); barLayout.spacing = 8; barLayout.childAlignment = TextAnchor.MiddleCenter;
        barLayout.childControlWidth = barLayout.childControlHeight = true; barLayout.childForceExpandWidth = barLayout.childForceExpandHeight = false;
        var fitter = bar.GetComponent<ContentSizeFitter>(); fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var barImage = bar.GetComponent<UnityEngine.UI.Image>(); if (barImage == null) barImage = bar.gameObject.AddComponent<UnityEngine.UI.Image>(); barImage.color = Panel;

        var root = Full("BuildingCatalog", canvas.transform);
        var ui = root.gameObject.AddComponent<BuildingCatalogUI>(); Set(ui, "catalog", catalog);
        var layer = Full("WindowLayer", root); layer.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, 0.35f);
        Set(ui, "windowLayer", layer.gameObject);
        var window = Rect("CatalogWindow", layer, 0, 0, 900, 688);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f); window.anchoredPosition = new Vector2(0, 70);
        window.gameObject.AddComponent<UnityEngine.UI.Image>().color = Panel;
        var shadow = window.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0, 0.4f); shadow.effectDistance = new Vector2(6, -8);
        Image("Accent", window, 0, 0, 4, 688, Accent).raycastTarget = false;
        Label("Eyebrow", window, 32, 24, 650, 24, 18, Muted).text = "건설 관리";
        Label("Title", window, 32, 56, 650, 48, 32, Text, true).text = "건물 목록";
        Set(ui, "countText", Label("Count", window, 32, 112, 650, 28, 18, Muted));
        Set(ui, "closeButton", Button("Close", window, 820, 24, 48, 48, "X"));
        var scrollRoot = Rect("BuildingScroll", window, 32, 152, 836, 408);
        var scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 38;
        var viewport = Rect("Viewport", scrollRoot, 0, 0, 816, 408);
        viewport.gameObject.AddComponent<UnityEngine.UI.Image>().color = Color.clear; viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect("Content", viewport, 0, 0, 0, 0);
        content.anchorMax = new Vector2(1, 1);
        var grid = content.gameObject.AddComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(260, 196); grid.spacing = new Vector2(16, 16);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 3;
        var size = content.gameObject.AddComponent<ContentSizeFitter>(); size.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var track = Image("Scrollbar", scrollRoot, 828, 0, 8, 408, Card);
        var thumb = Image("Handle", track.transform, 0, 0, 0, 0, Accent); Stretch(thumb.rectTransform);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>(); scrollbar.handleRect = thumb.rectTransform; scrollbar.targetGraphic = thumb; scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.viewport = viewport; scroll.content = content; scroll.verticalScrollbar = scrollbar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        Set(ui, "scroll", scroll);
        Set(ui, "entryPrefab", CreateEntryPrefab());
        var hint = Label("Hint", window, 32, 592, 836, 64, 18, Muted); hint.textWrappingMode = TextWrappingModes.Normal;
        Set(ui, "hint", hint);
        var toggle = Button("OpenCatalog", root, 0, 0, 184, 56, "건물 목록  B");
        Set(ui, "toggleButton", toggle);
        ConfigureDemolitionButton(ui, toggle);

        var contextLayer = Full("ContextLayer", root); var contextCanvas = contextLayer.gameObject.AddComponent<Canvas>(); contextCanvas.overrideSorting = true; contextCanvas.sortingOrder = 20;
        contextLayer.gameObject.AddComponent<GraphicRaycaster>();
        var dismiss = Full("OutsideMenu", contextLayer); dismiss.gameObject.AddComponent<UnityEngine.UI.Image>().color = Color.clear;
        Set(dismiss.gameObject.AddComponent<CatalogContextDismiss>(), "owner", ui);
        var menu = Rect("ContextMenu", contextLayer, 0, 0, 240, 128); menu.anchorMin = menu.anchorMax = new Vector2(0.5f, 0.5f);
        menu.gameObject.AddComponent<UnityEngine.UI.Image>().color = Panel;
        Set(ui, "contextLayer", contextLayer.gameObject); Set(ui, "contextMenu", menu);
        Set(ui, "buildButton", Button("Build", menu, 8, 8, 224, 52, "건설"));
        Set(ui, "assignButton", Button("AssignQuickslot", menu, 8, 68, 224, 52, "퀵슬롯 등록"));

        var ghost = Rect("DragGhost", root, 0, 0, 112, 112); ghost.anchorMin = ghost.anchorMax = new Vector2(0.5f, 0.5f); ghost.pivot = new Vector2(0.5f, 0.5f);
        var ghostCanvas = ghost.gameObject.AddComponent<Canvas>(); ghostCanvas.overrideSorting = true; ghostCanvas.sortingOrder = 30;
        var ghostGroup = ghost.gameObject.AddComponent<CanvasGroup>(); ghostGroup.blocksRaycasts = false; ghostGroup.interactable = false; ghostGroup.alpha = 0.85f;
        ghost.gameObject.AddComponent<UnityEngine.UI.Image>().color = Card;
        var ghostImage = Image("Preview", ghost, 8, 8, 96, 72, Color.white); ghostImage.raycastTarget = false; ghostImage.preserveAspect = true;
        Set(ui, "dragGhost", ghost); Set(ui, "dragImage", ghostImage);
        Set(ui, "dragName", Label("Name", ghost, 4, 84, 104, 24, 18, Text, false, TextAlignmentOptions.Center));
        contextLayer.gameObject.SetActive(false); ghost.gameObject.SetActive(false);
        // Internal references remain in the prefab; scene references are instance overrides.
        PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, "Assets/Prefabs/UI/PF_BuildingCatalog.prefab", InteractionMode.AutomatedAction);
        Set(ui, "placementManager", manager); Set(ui, "hotbar", bar); Set(ui, "details", Object.FindFirstObjectByType<BuildingDetailsUI>(FindObjectsInactive.Include));
        layer.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ui); PrefabUtility.RecordPrefabInstancePropertyModifications(layer.gameObject);
        bar.transform.SetAsLastSibling();
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(canvas.scene); bool saved = EditorSceneManager.SaveScene(canvas.scene);
        return new { saved, catalog = catalogPath, buildings = kinds.Length, quickslots = 10, columns = 3 };
    }
    private static void WritePreview(Texture2D source, string path)
    {
        var previous = RenderTexture.active; var target = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32);
        var copy = new Texture2D(256, 256, TextureFormat.RGBA32, false);
        try { Graphics.Blit(source, target); RenderTexture.active = target; copy.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); copy.Apply(); File.WriteAllBytes(path, copy.EncodeToPNG()); }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(copy); }
        AssetDatabase.ImportAsset(path);
    }
    private static void StyleHotbarPrefab()
    {
        const string path = "Assets/Prefabs/UI/PF_HotbarSlot.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var slot = root.GetComponent<HotbarSlotUI>(); var data = new SerializedObject(slot);
            var rect = (RectTransform)root.transform; rect.sizeDelta = new Vector2(96, 112);
            var layout = root.GetComponent<LayoutElement>(); if (layout == null) layout = root.AddComponent<LayoutElement>(); layout.preferredWidth = 96; layout.preferredHeight = 112;
            var background = (UnityEngine.UI.Image)data.FindProperty("backgroundImage").objectReferenceValue; background.color = Card; background.raycastTarget = true;
            data.FindProperty("normalColor").colorValue = Card; data.FindProperty("selectedColor").colorValue = new Color(0.18f, 0.42f, 0.37f);
            var icon = (UnityEngine.UI.Image)data.FindProperty("iconImage").objectReferenceValue; icon.gameObject.SetActive(true); icon.raycastTarget = false; icon.preserveAspect = true;
            Position(icon.rectTransform, 8, 24, 80, 60);
            var key = (TMP_Text)data.FindProperty("keyText").objectReferenceValue; Style(key, 18, Muted, true); Position(key.rectTransform, 8, 4, 80, 24);
            var name = (TMP_Text)data.FindProperty("buildingNameText").objectReferenceValue; Style(name, 14, Text, false); Position(name.rectTransform, 4, 88, 88, 20); name.alignment = TextAlignmentOptions.Center;
            data.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    public static void ConfigureDemolitionButton(BuildingCatalogUI ui, UnityEngine.UI.Button toggle)
    {
        var rect = (RectTransform)toggle.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.right;
        rect.anchoredPosition = new Vector2(-24, 24);
        var button = Object.Instantiate(toggle, rect.parent);
        button.name = "ConfirmDemolition";
        button.transform.SetSiblingIndex(rect.GetSiblingIndex() + 1);
        ((RectTransform)button.transform).anchoredPosition += Vector2.up * (rect.rect.height + 12);
        var label = button.GetComponentInChildren<TMP_Text>();
        label.text = "삭제";
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        button.image.color = Color.white;
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = new Color(0.76f, 0.15f, 0.18f);
        colors.highlightedColor = new Color(0.91f, 0.22f, 0.23f);
        colors.pressedColor = new Color(0.55f, 0.08f, 0.12f);
        colors.disabledColor = new Color(0.23f, 0.26f, 0.29f, 0.88f);
        button.colors = colors;
        button.interactable = false;
        button.gameObject.SetActive(false);
        Set(ui, "demolitionButton", button);
    }

    private static BuildingCatalogEntryUI CreateEntryPrefab()
    {
        var root = Rect("BuildingCatalogEntry", null, 0, 0, 260, 196);
        var background = root.gameObject.AddComponent<UnityEngine.UI.Image>(); background.color = Card;
        var entry = root.gameObject.AddComponent<BuildingCatalogEntryUI>(); Set(entry, "background", background);
        var preview = Image("BuildingPreview", root, 20, 8, 220, 132, Color.white); preview.raycastTarget = false; preview.preserveAspect = true; Set(entry, "preview", preview);
        Set(entry, "title", Label("BuildingName", root, 16, 142, 228, 30, 24, Text, true));
        Set(entry, "footprint", Label("Footprint", root, 16, 172, 228, 24, 18, Muted));
        var asset = PrefabUtility.SaveAsPrefabAsset(root.gameObject, "Assets/Prefabs/UI/PF_BuildingCatalogEntry.prefab");
        Object.DestroyImmediate(root.gameObject); return asset.GetComponent<BuildingCatalogEntryUI>();
    }
    private static UnityEngine.UI.Button Button(string name, Transform parent, float x, float y, float w, float h, string text)
    {
        var image = Image(name, parent, x, y, w, h, Card); var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
        var colors = button.colors; colors.highlightedColor = new Color(1.5f, 1.7f, 1.7f); colors.selectedColor = colors.highlightedColor; colors.pressedColor = Accent; button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Label("Label", image.transform, 8, 0, w - 16, h, 22, Text, false, TextAlignmentOptions.Center).text = text; return button;
    }
    private static RectTransform Full(string name, Transform parent) { var rect = Rect(name, parent, 0, 0, 0, 0); Stretch(rect); return rect; }
    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f); r.offsetMin = r.offsetMax = Vector2.zero; }
    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform; Position(rect, x, y, w, h); return rect;
    }
    private static void Position(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
    private static UnityEngine.UI.Image Image(string n, Transform p, float x, float y, float w, float h, Color color) { var image = Rect(n, p, x, y, w, h).gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = color; return image; }
    private static TMP_Text Label(string n, Transform p, float x, float y, float w, float h, float size, Color color, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var label = Rect(n, p, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>(); Style(label, size, color, bold); label.alignment = alignment; return label;
    }
    private static void Style(TMP_Text label, float size, Color color, bool bold) { label.font = font; label.fontSize = size; label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal; label.color = color; label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Truncate; }
    private static void Set(Object target, string name, Object value) { var data = new SerializedObject(target); data.FindProperty(name).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo(); }
}
