using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class BuildingCatalogEntryUI : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private UnityEngine.UI.Image background;
    [SerializeField] private UnityEngine.UI.Image preview;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text footprint;
    [SerializeField] private Color normalColor = new(0.09f, 0.15f, 0.19f);
    [SerializeField] private Color hoverColor = new(0.15f, 0.28f, 0.31f);
    private BuildingCatalogUI owner;
    public BuildingDefinition Building { get; private set; }
    public void Setup(BuildingDefinition building, BuildingCatalogUI catalog)
    {
        Building = building; owner = catalog;
        preview.sprite = owner.Catalog.Preview(building); preview.enabled = preview.sprite != null;
        title.text = owner.Catalog.DisplayName(building);
        footprint.text = $"{building.Size.x} x {building.Size.y} 칸";
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right) owner.ShowContext(Building, eventData.position);
    }
    public void OnBeginDrag(PointerEventData eventData) { if (eventData.button == PointerEventData.InputButton.Left) owner.BeginEntryDrag(Building, eventData); }
    public void OnDrag(PointerEventData eventData) { if (eventData.button == PointerEventData.InputButton.Left) owner.MoveEntryDrag(eventData); }
    public void OnEndDrag(PointerEventData eventData) { if (eventData.button == PointerEventData.InputButton.Left) owner.EndEntryDrag(); }
    public void OnPointerEnter(PointerEventData eventData) => background.color = hoverColor;
    public void OnPointerExit(PointerEventData eventData) => background.color = normalColor;
    private void OnDisable() { if (background != null) background.color = normalColor; }
}
