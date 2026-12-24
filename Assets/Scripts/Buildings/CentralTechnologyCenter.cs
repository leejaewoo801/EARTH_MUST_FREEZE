public sealed class CentralTechnologyCenter : ResearchFacility
{
    public MilestoneProgress Progress => Building.GridSystem.Progress;
    protected override DeliveryOrder CurrentOrder => Progress.SelectedOrder;
    public bool CanApprove => Placed && Progress.CanApprove;

    public bool TryApprove(MilestoneDefinition displayedGoal) =>
        Placed && Progress.TryApprove(displayedGoal);
}
