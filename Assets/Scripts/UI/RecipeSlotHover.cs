using UnityEngine;
using UnityEngine.EventSystems;

public sealed class RecipeSlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private RecipeSelectionUI owner;
    private int slot;

    public void Initialize(RecipeSelectionUI owner, int slot)
    {
        this.owner = owner;
        this.slot = slot;
    }

    public void OnPointerEnter(PointerEventData eventData) => owner.HoverSlot(slot);
    public void OnPointerExit(PointerEventData eventData) => owner.HoverSlot(-1);
}
