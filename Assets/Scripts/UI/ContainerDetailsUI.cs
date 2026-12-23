using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ContainerDetailsUI : MonoBehaviour
{
    [SerializeField] private RectTransform panel;
    [SerializeField] private DraggableUIPanel header;
    [SerializeField] private TMP_Text title;
    [SerializeField] private Button close;
    [SerializeField] private AssemblyItemIcon[] slots;

    private ItemContainer container;
    private string displayName;
    private int page;

    public Vector2 Position => panel.anchoredPosition;
    public AssemblyItemIcon[] Slots => slots;
    public bool HasMultiplePages => container != null && container.SlotCount > slots.Length;

    private void Awake()
    {
        var owner = GetComponentInParent<BuildingDetailsUI>();
        if (owner != null) close.onClick.AddListener(owner.ClearSelection);
        else close.onClick.AddListener(() => gameObject.SetActive(false));
    }

    public void Bind(ItemContainer target, string name, Vector2 position)
    {
        container = target;
        displayName = name;
        panel.anchoredPosition = position;
        header.ClampToParent();
        page = 0;
        ChangePage(0);
    }

    public void ChangePage(int delta)
    {
        int lastPage = (container.SlotCount - 1) / slots.Length;
        page = Mathf.Clamp(page + delta, 0, lastPage);
        title.text = HasMultiplePages
            ? $"{displayName}  <size=60%>{page + 1} / {lastPage + 1}   PgUp / PgDn</size>"
            : displayName;
        Refresh();
    }

    public void Refresh()
    {
        // 빈칸도 원래 위치에 두고, 실제 용량을 벗어난 칸만 숨긴다.
        for (int i = 0; i < slots.Length; i++)
        {
            int index = page * slots.Length + i;
            bool visible = index < container.SlotCount;
            var view = slots[i];
            if (view.gameObject.activeSelf != visible) view.gameObject.SetActive(visible);
            var buffer = visible ? container.Slots[index] : null;
            view.SetItem(buffer?.Item, buffer?.Amount ?? 0);
        }
    }
}
