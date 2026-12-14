using UnityEngine;

// 제작법의 공정 분류다. 건물 분류와 이름이 같아도 번호는 독립적이다.
public enum RecipeCategory
{
    [InspectorName("미지정")] Unassigned = -1, // 분류가 비어 있던 제작법
    [InspectorName("채굴")] Mining = 0, // 자원 채굴
    [InspectorName("금속 분리")] MetalSeparation = 1, // 금속 성분 분리
    [InspectorName("정밀 추출")] PrecisionExtraction = 2, // 정밀 추출 공정
    [InspectorName("화학 추출")] ChemicalExtraction = 3, // 화학 추출 공정
    [InspectorName("금속 가공")] MetalProcessing = 4, // 금속 재료 가공
    [InspectorName("화학 가공")] ChemicalProcessing = 5, // 화학 재료 가공
    [InspectorName("화합물 배합")] CompoundMixing = 6, // 화합물 배합
    [InspectorName("합금 주조")] AlloyCasting = 7, // 합금 주조
    [InspectorName("부품 조립")] ComponentAssembly = 8, // 기계 부품 조립
    [InspectorName("반도체 가공")] SemiconductorFabrication = 9, // 반도체 제조 공정
    [InspectorName("전자 장치 제조")] ElectronicsFabrication = 10, // 전자 장치 제조
    [InspectorName("정밀 조립")] PrecisionAssembly = 11, // 정밀 조립 공정
    [InspectorName("종합 제조")] IntegratedFabrication = 12, // 기존 번호 유지
    [InspectorName("에너지 소자 제조")] EnergyComponentFabrication = 13, // 에너지 소자 생산
    [InspectorName("극저온 가공")] CryogenicProcessing = 14, // 극저온 공정
    [InspectorName("열역학 합성")] ThermodynamicSynthesis = 15 // 열역학 합성 공정
}
