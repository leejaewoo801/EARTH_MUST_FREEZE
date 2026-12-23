using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(AssemblyItemIcon))]
public sealed class AssemblyMaterialTooltip : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
{
    [SerializeField] private TMP_Text label;
    private RectTransform popup;
    private ItemDefinition item;
    private bool hovering;
    private Vector2 pointer;

    private void Awake() => popup = (RectTransform)label.transform.parent;

    public void SetItem(ItemDefinition material)
    {
        item = material;
        if (!hovering) return;
        if (item == null) Hide();
        else RefreshLabel();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (item == null) return;
        hovering = true;
        popup.gameObject.SetActive(true);
        ReadPointer(eventData);
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        label.text = item.ItemName;
        popup.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Ceil(label.preferredWidth) + 24);
        PositionPopup();
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        if (!hovering) return;
        ReadPointer(eventData);
        PositionPopup();
    }

    private void ReadPointer(PointerEventData eventData) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)popup.parent, eventData.position,
            eventData.enterEventCamera, out pointer);

    private void PositionPopup()
    {
        // 창을 화면 끝으로 옮겨도 팝업 전체가 미리보기 영역 안에 남도록 한다.
        var bounds = ((RectTransform)popup.parent).rect;
        float halfWidth = popup.rect.width / 2;
        float x = Mathf.Clamp(pointer.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
        float y = pointer.y - 10;
        if (y - popup.rect.height < bounds.yMin) y = pointer.y + 10 + popup.rect.height;
        popup.localPosition = new Vector3(x, y);
    }

    public void OnPointerExit(PointerEventData eventData) => Hide();
    private void OnDisable() => Hide();

    private void Hide()
    {
        if (!hovering) return;
        hovering = false;
        popup.gameObject.SetActive(false);
    }
}
