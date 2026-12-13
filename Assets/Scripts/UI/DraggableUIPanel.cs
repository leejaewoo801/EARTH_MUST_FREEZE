using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Attach to a raycastable title bar, not to the contents or close button.</summary>
public sealed class DraggableUIPanel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private RectTransform panel;
    [SerializeField] private bool keepOnScreen = true;
    [SerializeField, Min(0f)] private float screenMargin = 8f;
    private RectTransform parent;
    private Vector2 startPointer;
    private Vector2 startPosition;
    private int pointerId;
    private readonly Vector3[] corners = new Vector3[4];
    public bool IsDragging { get; private set; }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || panel == null) return;
        parent = panel.parent as RectTransform;
        if (parent == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position,
            eventData.pressEventCamera, out startPointer)) return;
        startPosition = panel.anchoredPosition;
        pointerId = eventData.pointerId;
        IsDragging = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!IsDragging || eventData.pointerId != pointerId || eventData.button != PointerEventData.InputButton.Left) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out Vector2 point))
        {
            panel.anchoredPosition = startPosition + point - startPointer;
            ClampToParent();
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (eventData.pointerId == pointerId && eventData.button == PointerEventData.InputButton.Left) IsDragging = false;
    }

    public void ClampToParent()
    {
        if (!keepOnScreen || panel == null || !(panel.parent is RectTransform bounds)) return;
        panel.GetWorldCorners(corners);
        Vector2 min = bounds.InverseTransformPoint(corners[0]);
        Vector2 max = bounds.InverseTransformPoint(corners[2]);
        Rect area = bounds.rect;
        Vector2 delta = Vector2.zero;
        float left = area.xMin + screenMargin, right = area.xMax - screenMargin;
        float bottom = area.yMin + screenMargin, top = area.yMax - screenMargin;
        if (min.x < left) delta.x = left - min.x;
        else if (max.x > right) delta.x = right - max.x;
        if (max.y > top) delta.y = top - max.y;
        else if (min.y < bottom) delta.y = bottom - min.y;
        // Oversized panels retain a reachable title bar on narrow windows.
        if (max.x - min.x > right - left) delta.x = left - min.x;
        if (max.y - min.y > top - bottom) delta.y = top - max.y;
        panel.anchoredPosition += delta;
    }

    private void OnDisable() => IsDragging = false;
}
