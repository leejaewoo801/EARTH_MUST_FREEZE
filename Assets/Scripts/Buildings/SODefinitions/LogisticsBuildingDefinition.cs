using UnityEngine;

// 포트 수는 별도 숫자를 저장하지 않고 실제 활성 배열에서 계산한다.
[CreateAssetMenu(fileName = "NewLogisticsBuilding", menuName = "Factory/Buildings/Logistics Building", order = 2)]
public class LogisticsBuildingDefinition : InputOutputBuildingDefinition
{
    [Header("Logistics")]
    [SerializeField] private LogisticsType logisticsType;
    [SerializeField, Min(1), Tooltip("기본 운송량 (개/분)")] private int baseTransportPerMinute = 60;
    [SerializeField] private bool requiresCargoNetwork;
    [SerializeField, Tooltip("화물망 또는 연결된 저장 시설에 직접 연결할 수 있습니다.")]
    private bool canConnectCargoNetwork = true;
    [SerializeField, Tooltip("다른 화물 파이프로 네트워크 연결을 전달합니다. 저장 시설은 끕니다.")]
    private bool canRelayCargo;
    [SerializeField, Min(1), Tooltip("통합 인벤토리에 더하는 수량. 엘리베이터는 지역 기본 용량입니다.")]
    private int addedInventoryCapacity = 20000;

    public sealed override BuildingKind Kind => BuildingKind.Logistics;
    public virtual LogisticsType Type => logisticsType;
    public override bool UsesInputPorts => Type is not (LogisticsType.CargoElevator or LogisticsType.CargoPipe or LogisticsType.CargoOutput);
    public override bool UsesOutputPorts => Type is not (LogisticsType.CargoElevator or LogisticsType.CargoPipe or LogisticsType.CargoInput);
    public bool UsesTransportRate => Type is LogisticsType.General or LogisticsType.Conveyor or
        LogisticsType.Merger or LogisticsType.Splitter or LogisticsType.CargoInput or LogisticsType.CargoOutput;
    public virtual bool UsesCargoNetwork => Type is LogisticsType.General or LogisticsType.CargoElevator or
        LogisticsType.CargoPipe or LogisticsType.CargoInput or LogisticsType.CargoOutput;
    public virtual bool AddsInventoryCapacity => Type == LogisticsType.CargoElevator;
    public int BaseTransportPerMinute => UsesTransportRate ? baseTransportPerMinute : 0;
    public virtual bool RequiresCargoNetwork => UsesCargoNetwork && requiresCargoNetwork;
    public bool CanConnectCargoNetwork => UsesCargoNetwork && canConnectCargoNetwork;
    public bool CanRelayCargo => CanConnectCargoNetwork && canRelayCargo;
    public int AddedInventoryCapacity => AddsInventoryCapacity ? addedInventoryCapacity : 0;

    protected override string GetPortCountError()
    {
        // 일반 물류는 양쪽 모두 0개 이상을 허용한다.
        return Type switch
        {
            LogisticsType.Conveyor => CheckCount(1, 1),
            LogisticsType.Merger => CheckCount(3, 1),
            LogisticsType.Splitter => CheckCount(1, 3),
            LogisticsType.CargoInput => CheckCount(1, 0),
            LogisticsType.CargoOutput => CheckCount(0, 1),
            LogisticsType.CargoPipe or LogisticsType.CargoElevator => CheckCount(0, 0),
            LogisticsType.Storage => "저장 시설은 Storage Building 메뉴에서 생성하세요.",
            _ => null
        };
    }

    private string CheckCount(int inputs, int outputs) =>
        InputPorts.Count == inputs && OutputPorts.Count == outputs
            ? null : $"선택한 물류 기능에는 입력 {inputs}개와 출력 {outputs}개가 필요합니다.";

    public override string GetValidationError()
    {
        string error = base.GetValidationError();
        if (error != null) return error;
        if (UsesTransportRate && baseTransportPerMinute < 1) return "기본 운송량은 1 이상이어야 합니다.";
        if (AddsInventoryCapacity && addedInventoryCapacity < 1) return "추가 저장 용량은 1 이상이어야 합니다.";
        if (UsesCargoNetwork && !CanConnectCargoNetwork && (RequiresCargoNetwork || canRelayCargo))
            return "화물망이 필요하거나 화물을 전달하는 시설은 화물망 연결을 허용하세요.";
        return null;
    }
}
