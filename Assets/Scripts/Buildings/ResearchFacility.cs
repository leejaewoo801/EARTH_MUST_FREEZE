using UnityEngine;

// 각 시설은 현재 목표의 주문만 제공한다. 입구, 잉여품 처리와 창고 제한은 공통이다.
[RequireComponent(typeof(BuildingInstance))]
public abstract class ResearchFacility : ItemReceiver
{
    protected BuildingInstance Building { get; private set; }
    protected abstract DeliveryOrder CurrentOrder { get; }
    protected bool Placed => isActiveAndEnabled && Building != null && Building.IsInitialized &&
        Building.GridSystem != null && Building.GridSystem.HasBuilding(gameObject);
    protected virtual void Awake() => Building = GetComponent<BuildingInstance>();

    public bool CargoConnected => Placed &&
        Building.Definition is ResearchBuildingDefinition { SendSurplusToCargoNetwork: true } &&
        Building.GridSystem.CargoNetwork.IsConnected(Building);

    public sealed override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (!Placed || Time.timeScale == 0f || item == null || amount <= 0 ||
            !Building.AcceptsFrom(sourceCell)) return 0;

        return Deliver(CurrentOrder, Building.GridSystem.Warehouse, CargoConnected, item, amount);
    }

    // 다른 지역에서 계속 가동되는 납품 벨트도 동일한 주문과 잉여품 규칙을 사용한다.
    internal static int Deliver(DeliveryOrder order, WarehouseInventory warehouse, bool connected, ItemDefinition item, int amount)
    {
        int accepted = order?.Deliver(item, amount) ?? 0;
        if (accepted < amount && connected)
            accepted += warehouse.Add(item, amount - accepted);
        return accepted;
    }
}
