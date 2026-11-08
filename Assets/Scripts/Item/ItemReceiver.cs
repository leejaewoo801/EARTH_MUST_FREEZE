using UnityEngine;

public abstract class ItemReceiver : MonoBehaviour
{
    // 실제로 받은 아이템 수량 반환
    public abstract int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell);
}
