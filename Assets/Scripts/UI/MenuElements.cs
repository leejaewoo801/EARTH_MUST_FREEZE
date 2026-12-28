using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 두 메뉴에서 데이터 수에 따라 달라지는 요소만 생성한다. 좌표는 부모의 왼쪽 위 기준이다.
internal static class MenuElements
{
    public static readonly Color IconColor = new Color32(218, 220, 220, 255);

    private static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    public static Image Box(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        var image = Place(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Image FramedIcon(Transform parent, string name, float x, float y, float size, Sprite frame, Sprite sprite)
    {
        var background = Box(parent, name, x, y, size, size, Color.white);
        background.sprite = frame;
        if (sprite != null)
        {
            float inset = Mathf.Ceil(size * 0.06f);
            var icon = Box(background.transform, "Icon", inset, inset, size - 2 * inset, size - 2 * inset, Color.white);
            icon.sprite = sprite;
            icon.preserveAspect = true;
        }
        return background;
    }

    public static TMP_Text Label(Transform parent, TMP_FontAsset font, string text, float x, float y,
        float width, float height, float size, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var label = Place(parent, "Label", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        label.text = text;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    public static TMP_Text Choice(Transform parent, TMP_FontAsset font, string name, string text, float x, float y,
        float width, float height, float size, UnityEngine.Events.UnityAction select, bool center = false)
    {
        var box = Box(parent, name, x, y, width, height, Color.white);
        box.raycastTarget = true;
        var button = box.gameObject.AddComponent<Button>();
        button.targetGraphic = box;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = Color.clear;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.065f);
        colors.pressedColor = new Color(1f, 1f, 1f, 0.14f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        box.CrossFadeColor(Color.clear, 0f, true, true);
        button.onClick.AddListener(select);
        var label = Label(box.transform, font, text, 0, 0, width, height, size,
            center ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
        label.fontStyle = center ? FontStyles.Bold : FontStyles.Normal;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = size * 0.72f;
        return label;
    }

    public static TMP_Text AddContextTitle(RectTransform menu, TMP_FontAsset font)
    {
        const float height = 48;
        const float padding = 16;
        float textWidth = menu.rect.width - 2 * padding;
        foreach (RectTransform action in menu)
        {
            action.anchoredPosition += Vector2.down * height;
            // 클릭 영역은 유지하고 두 메뉴의 텍스트 시작점만 제목에 맞춘다.
            var label = action.GetComponentInChildren<TMP_Text>(true);
            label.alignment = TextAlignmentOptions.Left;
            var rect = label.rectTransform;
            rect.anchoredPosition = new Vector2(padding - action.anchoredPosition.x, rect.anchoredPosition.y);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
        }
        menu.sizeDelta += Vector2.up * height;
        var title = Label(menu, font, "", padding, 0, textWidth, height, 21);
        title.name = "BuildingName";
        title.transform.SetAsFirstSibling();
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true;
        title.fontSizeMin = 13;
        title.fontSizeMax = 21;
        title.color = new Color32(174, 224, 234, 255);
        Box(menu, "TitleDivider", 10, height, menu.rect.width - 20, 1, new Color(1, 1, 1, 0.35f));
        return title;
    }

    public static void Clear(Transform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
            Object.Destroy(child.gameObject);
        }
    }

    public static void ResetScroll(ScrollRect scroll, float height)
    {
        scroll.StopMovement();
        scroll.content.sizeDelta = new Vector2(0, height);
        scroll.content.anchoredPosition = Vector2.zero;
    }
}
