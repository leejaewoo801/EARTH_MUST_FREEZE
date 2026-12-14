using UnityEngine;

// 직렬화된 번호는 변경하거나 재사용하지 않는다.
public enum ItemCategory
{
    [InspectorName("미지정")] Unassigned = -1, // 분류가 비어 있던 아이템
    [InspectorName("원재료")] RawMaterial = 0, // 가공 전 원재료
    [InspectorName("금속 자원")] MetalResource = 1, // 금속 계열 자원
    [InspectorName("비금속 자원")] NonMetalResource = 2, // 비금속 계열 자원
    [InspectorName("가공 재료")] ProcessedMaterial = 3, // 가공을 마친 재료
    [InspectorName("기초 부품")] BasicMechanicalPart = 4, // 기초 기계 부품
    [InspectorName("심화 부품")] AdvancedMechanicalPart = 5, // 심화 기계 부품
    [InspectorName("최첨단 부품")] CuttingEdgeMechanicalPart = 6, // 최첨단 기계 부품
    [InspectorName("전자 소자")] ElectronicComponent = 7, // 전자 장치용 소자
    [InspectorName("전자 장치")] ElectronicDevice = 8, // 일반 전자 장치
    [InspectorName("첨단 전자 장치")] AdvancedElectronicDevice = 9, // 첨단 전자 장치
    [InspectorName("핵심 장치")] CoreDevice = 10, // 핵심 기능을 맡는 장치
    [InspectorName("최첨단 모듈")] CuttingEdgeModule = 11, // 최첨단 모듈
    [InspectorName("최종 목표물")] FinalObjective = 12, // 기존 목표물 번호 유지
    [InspectorName("에너지 장치")] EnergyDevice = 13, // 에너지 공급 장치
    [InspectorName("열 제어 장치")] ThermalControlDevice = 14, // 열 관리 장치
    [InspectorName("방호 장비")] ProtectiveEquipment = 15, // 지역 개척용 장비
    [InspectorName("P.A.C.T.E.R.")] Pacter = 16 // 최종 조립품
}
