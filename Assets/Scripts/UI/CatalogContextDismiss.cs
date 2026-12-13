using UnityEngine;
using UnityEngine.EventSystems;

public sealed class CatalogContextDismiss : MonoBehaviour, IPointerDownHandler
{
    [SerializeField] private BuildingCatalogUI owner;
    public void OnPointerDown(PointerEventData eventData) => owner.HideContext();
}
