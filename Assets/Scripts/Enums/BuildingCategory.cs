using UnityEngine;

// 설비의 용도에 따른 분류로, 입출력 구조를 결정하는 건물 클래스와는 별개다.
public enum BuildingCategory
{
    [InspectorName("미지정")] Unassigned = -1, // 분류가 비어 있던 건물
    [InspectorName("채굴 설비")] Mining = 0, // 광물 채굴
    [InspectorName("추출 설비")] Extraction = 1, // 자원 추출
    [InspectorName("금속 가공 설비")] MetalProcessing = 2, // 금속 가공
    [InspectorName("화학 가공 설비")] ChemicalProcessing = 3, // 화학 가공
    [InspectorName("전자 제조 설비")] ElectronicsManufacturing = 4, // 전자 제품 제조
    [InspectorName("조립 설비")] Assembly = 5, // 부품 조립
    [InspectorName("특수 제조 설비")] SpecializedFabrication = 6, // 특수 제조
    [InspectorName("물류 설비")] Logistics = 7, // 아이템 운송과 분배
    [InspectorName("저장 설비")] Storage = 8, // 아이템 보관
    [InspectorName("발전 설비")] PowerGeneration = 9, // 전력 생산
    [InspectorName("냉각 설비")] Cooling = 10, // 온도 제어
    [InspectorName("연구 설비")] Research = 11, // 기술 연구
    [InspectorName("특수 시설")] Special = 12 // 특수 목적 시설
}
