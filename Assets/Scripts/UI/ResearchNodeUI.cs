using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ResearchNodeUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private ResearchMenuUI menu;
    private Image icon;
    private string description;

    internal void Initialize(ResearchMenuUI owner, Image image, string text)
    {
        menu = owner;
        icon = image;
        description = text;
    }

    public void OnPointerEnter(PointerEventData data)
    {
        icon.color = Color.white;
        menu.ShowInfo(icon.rectTransform, description);
    }

    public void OnPointerExit(PointerEventData data)
    {
        icon.color = MenuElements.IconColor;
        menu.HideInfo();
    }

    private void OnDisable()
    {
        if (icon != null) icon.color = MenuElements.IconColor;
    }
}
