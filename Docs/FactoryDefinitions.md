# EARTH MUST FREEZE!! 데이터 정의와 Inspector 사용법

Unity 6000.3.25f1, CraftPlan schemaVersion 9 기준이다. 이 문서는 수동 입력용 ScriptableObject 정의와 기존 프로토타입의 연결 범위를 설명한다.

## 1. 기준 자료와 현재 구조

- `FactoryDefinition`에 게임 ID와 선택적 CraftPlan UUID를 둔다. `UnlockableDefinition`에 기술 티어와 해금 마일스톤을 둔다.
- `BuildingDefinition`의 포트는 건물 유형별로 검사한다. `LogisticsType.Conveyor`만 경로 모드로 배치한다. 병합기와 분배기도 `Conveyor`로 운송하며, 설치 방향에 따라 SO의 고정 포트를 회전한다.
- 제공된 `메인 마일스톤.craftplan`에서 아이템 93종, 건물 41종, 제작법 94종, 마일스톤 36개, 연구 7계통을 확인했다. T0~T7을 사용하며 연구는 기초 상태 7개와 실제 연구 단계 36개다. 제작법별 입력 종류 수는 0종 2개, 1종 28개, 2종 13개, 3종 50개, 4종 1개다. 현재 출력은 모두 한 종류지만 정의는 복수 출력을 지원한다.
- PDF의 화물망, 연구, 환경 안정화, 마일스톤 조건도 대조했다. JSON의 시각 편집용 그래프와 화면 설정은 제외했다.

## 2. 추가한 스크립트

경로는 별도 표기가 없으면 `Assets/Scripts` 기준이다. 건물 SO 클래스는 현재 `Buildings/SODefinitions`에 모여 있다.

| 경로 | 역할 |
| --- | --- |
| `UnlockableDefinition.cs` | 한 번 해금하는 정의의 티어·마일스톤 공통화 |
| `Item/ItemAmount.cs` | 아이템 참조와 수량 및 수량 검증 |
| `Buildings/SODefinitions/LogisticsBuildingDefinition.cs` | 물류 기능, 포트, 운송량, 화물망, 통합 용량 |
| `Buildings/SODefinitions/ResearchBuildingDefinition.cs` | 입력 전용 연구 시설, 마일스톤 관리, 연구 목록과 잉여 재료 입고 |
| `Buildings/SODefinitions/InfrastructureBuildingDefinition.cs` | 일반 기반 시설과 환경 안정화 장치, 단계별 성능·면적·소모량 |
| `Research/ResearchDefinition.cs`, `Research/ResearchLevelData.cs`, `Research/ResearchEffectData.cs` | 연구 계통, 단계별 해금·비용, 효과와 단위 검증 |
| `Milestones/MilestoneDefinition.cs` | 세부 마일스톤과 완료 조건 |
| `Enums/BuildingKind.cs`, `Enums/LogisticsType.cs`, `Enums/StorageType.cs`, `Enums/InfrastructureType.cs` | 건물 상위 분류와 기능 |
| `Enums/ResearchBuildingType.cs`, `Enums/ResearchCategory.cs`, `Enums/ResearchEffectType.cs`, `Enums/MilestoneRequirementType.cs` | 연구 시설·계통·효과와 마일스톤 조건 분류 |
| `Editor/FactoryDefinitionEditor.cs`, `Editor/FactoryDefinitionValidation.cs` | Inspector 경고와 전체 정의 검사 메뉴 |
| 프로젝트 루트 `Tests/FactoryDefinitionVerification.cs` | 저장하지 않는 임시 SO로 수행하는 편집 모드 검사 |

## 3. 수정한 스크립트

| 경로 | 변경점 |
| --- | --- |
| `FactoryDefinition.cs` | 기존 ID 유지, 선택적 UUID, 설명, 표시 이름 API와 형식 검증 |
| `Item/ItemDefinition.cs` | 태그, 기본 제작법, raw와 생산품 검증 |
| `Item/ProcessingRecipeDefinition.cs` | 입력·출력 목록, 시간, 사용 건물, 기본 여부, 이전 단일 필드 호환 |
| `Enums/ItemCategory.cs`, `Enums/RecipeCategory.cs` | 미정의 분류를 마지막 번호 뒤에 추가 |
| `Buildings/SODefinitions/BuildingDefinition.cs` | 공통 건설·환경 설정, 클래스 기반 분류, 유형별 포트 및 지원 제작법 검사 |
| `Buildings/SODefinitions/InputOutputBuildingDefinition.cs` | 사용하지 않는 포트는 런타임에서 빈 목록으로 노출 |
| `Buildings/SODefinitions/ProductionBuildingDefinition.cs` | 추가 자원 노드와 지원 채굴 제작법 |
| `Buildings/SODefinitions/ProcessingBuildingDefinition.cs` | 지원 목록, 추천 제작법과 출력별 선택 설정 |
| `Buildings/SODefinitions/StorageBuildingDefinition.cs` | 물류의 하위 정의, 컨테이너와 통합 용량 확장 구분 |
| `Buildings/SODefinitions/StructureBuildingDefinition.cs` | 구조물 분류 및 포트 없는 배치 유지 |
| `Buildings/Editor/BuildingDefinitionEditor.cs` | 읽기 전용 분류, 기능별 필드 표시, 검증 안내 |
| `Grid/GridSystem.cs` | 설치 가능 노드를 채취 건물 정의로 검사 |
| `Buildings/Miner.cs`, `Buildings/RecipeProcessor.cs`, `Buildings/ItemContainer.cs` | 자원별 채굴과 복수 재료 가공, 슬롯 순서 출고 |
| 프로젝트 루트 `Tests/BuildingDefinitionVerification.cs` | 생성 메뉴와 포트 조건 갱신, 신규 물류 벨트, 생산 통계, 재료 부족 대기 검증 |

## 4. 상속 구조

괄호 안의 추상 클래스는 Project 창에서 직접 생성할 수 없다.

```text
ScriptableObject
└─ FactoryDefinition (추상)
   ├─ UnlockableDefinition (추상)
   │  ├─ ItemDefinition
   │  ├─ ProcessingRecipeDefinition
   │  └─ BuildingDefinition (추상)
   │     ├─ ProductionBuildingDefinition
   │     ├─ ResearchBuildingDefinition
   │     ├─ StructureBuildingDefinition
   │     └─ InputOutputBuildingDefinition (추상)
   │        ├─ ProcessingBuildingDefinition
   │        ├─ LogisticsBuildingDefinition
   │        │  └─ StorageBuildingDefinition
   │        └─ InfrastructureBuildingDefinition
   ├─ ResearchDefinition
   └─ MilestoneDefinition
```

자원 노드의 `ResourceDefinition`은 기존의 독립 SO다. 아이템과 건물의 `ItemName`, `BuildingName`을 유지하며 공통 표시명은 `DisplayName`으로 읽는다. `Tier`는 해금 대상과 마일스톤, 개별 연구 단계에서 읽는다.

## 5. 역할과 설정

- **아이템**은 표시용 아이콘과 월드 프리팹, 최대 스택, 태그, 기본 제작법, 원본 raw 플래그를 가진다. raw와 제작법은 함께 지정할 수 있다. 채굴 가능 여부를 raw로 결정하지 않는다.
- **제작법**의 입출력은 1회분이다. 채굴은 입력 0개를 허용하고 출력은 한 개 이상 필요하다. 같은 생산품에 여러 제작법을 만들 수 있다. 제작 시간은 초 단위다.
- **연구**는 계통당 에셋 하나다. Lv.0을 첫 원소로 두고 이후 레벨을 순서대로 추가한다. 각 레벨은 별도의 티어, 해금 마일스톤, 요구 재료와 복수 효과를 가진다. 레벨 상한은 없다. 연구의 담당 건물과 그 시설의 지원 연구 목록을 함께 지정한다.
- **마일스톤**은 티어, 세부 순서, 티어 진입 여부, 기본 해금 여부, 상위·선행 관계와 완료 조건을 가진다. T6-2는 각 대상의 누적 생산량 10개, T7 진입은 대상 4종 각각 최초 생산, P.A.C.T.E.R. 완성은 해당 아이템 최초 생산으로 입력한다. 납품·소모와 별개다.
- **건물 공통**에는 크기, 두 프리팹, 아이콘, 건설 비용, 플레이어 건설 가능 여부, 월드 수량 제한과 환경 규칙이 있다. 건물 분류는 클래스에서 결정한다. 기존 설비 용도는 별도 필드다.

| 생성 메뉴 | 포트와 설정 |
| --- | --- |
| Production Building | 출력 1개 이상. 기존 Required Resource와 Additional Resources 중 하나를 허용한다. 둘 다 비우면 자원 종류 제한이 없다. 현재 채굴기는 노드의 생산품과 일치하는 채굴 제작법의 시간·수량을 사용한다. |
| Processing Building | 입력이 1개 이상 필요하다. Store Output Internally를 켜면 출력 포트 없이 완성품을 내부에 보관한다. 그 외에는 출력이 1개 이상 필요하다. Supported Recipes에 제작법을 등록한다. 추천 제작법은 선택 목록 맨 위에 표시한다. Recipe Per Output을 켜면 물리적 출력 포트마다 별도로 지정할 수 있다. |
| Logistics Building | 일반 물류는 양쪽 모두 비울 수 있다. 벨트는 1/1, 병합기 3/1, 분배기 1/3, 엘리베이터·파이프 0/0, 입고 노드 1/0, 출고 노드 0/1이다. 기본 운송량은 개/분이다. 화물망 필요·연결·전달과 엘리베이터 기본 용량을 설정한다. |
| Storage Building | 독립형은 입력과 출력 각각 1개 이상이며 새 정의는 10슬롯, 슬롯당 100개로 시작한다. 통합 확장은 포트가 없고 화물망이 필요하다. Added Inventory Capacity에 10000 또는 40000 등을 지정한다. 파이프에 연결을 전달하는 Can Relay Cargo는 저장소에서 끈다. |
| Research Building | 입력 1개 이상, 출력 없음. 시설 유형 8종, 마일스톤 관리 여부, 지원 연구와 잉여 입고를 설정한다. 신규 정의의 월드 한도는 1개다. |
| Infrastructure Building | 일반형은 입출력 수를 독립적으로 지정한다. 환경 안정화 장치는 입력 전용이다. 소비 아이템, 관련 연구, 레벨별 강도·범위·수량, 소비 주기, 최대 비상 가동 시간과 복구율을 설정한다. |
| Structure Building | 공통 건설·배치 정보만 사용한다. 포트, 제작법, 연구 필드가 없다. |

안정화 장치의 Lv.0은 범위와 소비량을 0으로 둘 수 있다. Lv.1~6은 21×21~31×31칸, 60초당 5~10개를 입력할 수 있다. 비상 가동 600초와 정상 가동 1초당 0.5초 복구가 초깃값이다.

## 6. 공통 자료형과 enum

- `ItemAmount`는 아이템 참조와 1 이상의 정수 수량이다. 건설 비용·연구 비용·제작 입출력에 재사용하며 한 슬롯의 최대 스택과 독립적이다.
- `BuildingPort`는 기존 로컬 X·Z 좌표와 외부를 향하는 면을 사용한다. 회전 전 왼쪽 아래가 (0,0)이다. 예를 들어 시계 방향 90도면 (x,z)를 (z,너비−1−x)로 바꾸고 방향도 한 단계 회전한다. 회전된 좌표에 배치 원점을 더한다. 포트 개수는 활성 배열의 길이다. 범위 밖, 내부 방향, 같은 칸과 면의 중복을 거부한다.
- `ItemCategory`는 13~16에 에너지 장치, 열 제어 장치, 방호 장비, P.A.C.T.E.R.를 추가했다. `RecipeCategory`는 13~15에 에너지 소자 제조, 극저온 가공, 열역학 합성을 추가했다. 기존 번호와 `TechnologyTier` 0~9, `BuildingCategory`는 유지했다.
- `BuildingKind`는 최상위 6종이다. `LogisticsType`, `StorageType`, `InfrastructureType`, `ResearchBuildingType`은 개별 기능을 선택한다. `ResearchCategory`에는 원본의 미지정도 있다.
- `ResearchEffectData`의 `ResearchEffectType`에는 속도·수율의 최종 배율, 분당 운송량, 최대 안정화 레벨이 있다. 예를 들어 추출 효율 Lv.2에는 1.5와 1.25를 각각 입력한다. 이전 단계와 누적 곱하지 않는다. 운송량은 양의 정수, 안정화는 0 이상 정수다.
- `MilestoneRequirement`는 `MilestoneRequirementType`으로 납품 및 소모, 누적 생산량, 최초 생산을 구별한다. 최초 생산의 유효 수량은 1이다.

## 7. Inspector 사용 순서

1. Project 창의 원하는 폴더를 우클릭하고 **Create → Factory**에서 Item Definition, Recipe Definition, Research Definition, Milestone Definition 또는 **Buildings** 아래의 일곱 메뉴 중 하나를 선택한다.
2. 이름, 설명, 게임 ID를 입력한다. 분류·티어는 한글 드롭다운으로 선택한다. Craft Plan Uuid는 선택 사항이다. 마일스톤에는 고정된 코드 형식이 없다.
3. 참조할 에셋을 먼저 만든 다음 Inspector에서 연결한다. 포트 목록은 건물 크기를 정한 후 각 칸과 면을 설정한다. 기능 변경으로 숨긴 포트는 기존 좌표를 보존하고 유효 포트 목록에서는 제외한다.
4. 제작법의 **Building**을 먼저 정하고 같은 제작법을 해당 건물의 **Supported Recipes**에 등록한다. 가공 건물의 **추천 제작법**은 그 목록에서 선택한다. 설치한 건물의 제작법은 플레이어가 직접 고른다. 아이템의 Default Recipe가 해당 아이템을 출력하는지도 검사한다.
5. 세부 해금 시점이 있으면 같은 티어의 **Unlock Milestone**을 지정한다. 연구는 Levels 원소마다 입력한다. Lv.0의 비용 목록은 비워도 된다.
6. Inspector에서 첫 번째 문제를 확인한다. **Tools → Factory → Validate Definitions**로 프로젝트의 정의별 경고, 중복 ID·UUID와 마일스톤 순환을 확인한다. 비어 있는 ID와 UUID는 중복 검사에서 제외한다. 검증은 다른 에셋을 수정하지 않는다.

## 8. CraftPlan과 Unity 대응

| 원본 필드 | Unity 정의 |
| --- | --- |
| 공통 `code`, `id`, `name`, `description` | `m_ID` → ID, `craftPlanUuid`, 각 클래스의 이름 필드 → DisplayName, `description`. 코드 형식은 ITM·BLD·RCP·RSC 뒤에 하이픈과 숫자 네 자리다. Unity GUID는 그대로 둔다. |
| `unlockTierId` | UUID가 가리키는 MilestoneDefinition 참조. 상위 티어는 `tier`에서 비교하며 불일치 시 안내한다. |
| items의 `category`, `tags`, `raw`, `defaultRecipeId` | ItemCategory, 문자열 배열, bool, 기본 제작법 참조 |
| buildings의 `category`, `sizeX`, `sizeZ`, `inputSlots`, `outputSlots` | Kind, Vector2Int의 x·y, InputPorts·OutputPorts의 Count. JSON에 없는 포트 좌표·방향은 직접 지정한다. |
| buildings의 `supportedRecipeIds`, `requirements` | 지원 제작법 배열, constructionCosts |
| catalog.buildingCategoryRules | 각 건물의 limitNewConstruction, penalizeExistingFacilities |
| recipes의 `category`, `inputs`, `outputs`, `productionTime`, `buildingId`, `isDefault` | RecipeCategory, 두 ItemAmount 배열, processingTime, building, isDefault |
| research의 `category`, `researchBuildingId`, `targetBuildingIds`, `levels` | ResearchCategory, 연구 건물, 효과 대상 건물 배열, ResearchLevelData 배열 |
| levels의 `level`, `unlockTierId`, `requirements`, `effects.type/value` | 레벨 번호, 세부 마일스톤 참조, 연구 비용, 효과 enum과 float 값 |
| milestones의 `tier`, `subTier`, `parentId`, `prerequisites`, `requirements` | 티어, 세부 순서, 상위 참조, 선행 참조 배열, 조건 배열. 진입 여부와 기본 해금은 별도 체크박스다. |

### 마일스톤과 연구 카탈로그

`Assets/ScriptableObjects/ProgressionCatalog.asset`에 `메인 마일스톤.craftplan`의 마일스톤 36개와 연구 7계통을 연결했다. 이후 화면에서 카탈로그 한 개를 참조하면 된다. 별도 진행도, 해금 처리, 연구 효과 적용은 포함하지 않는다.

| 조회 | 용도 |
| --- | --- |
| `GetTierName(tier)` | T0은 원본의 ‘기초 산업’, T1~7은 티어 진입 마일스톤 이름 |
| `Milestones`, `GetMilestones(tier)` | 전체 또는 해당 티어의 마일스톤을 표시 순서대로 조회 |
| `GetUnlocks(milestone)` | CraftPlan의 `unlockTierId`로 분류한 표시용 아이템·건물·제작법 이름. 연구는 각 단계의 `UnlockMilestone`에서 조회 |
| `MilestoneFacility` | 마일스톤을 담당하는 중앙 기술 개발 센터 |
| `Research` | 원본 순서의 연구 계통. 각 계통의 `ResearchBuilding`, `TargetBuildings`, `Levels`로 담당 시설, 효과 대상과 단계 조회 |

- `Milestones/`의 각 정의에는 원본 UUID를 보존했다. 원본에 마일스톤 코드가 없어 `ID`는 비어 있다. 저장용 식별자로는 `CraftPlanUuid`를 사용한다.
- `PF_GameMenu`는 씬의 마일스톤·연구 버튼과 연결된다. `GameMenuUI.SetUnlockedTier(tier, subTier)`로 최고 해금 티어와 해당 티어에서 열린 마지막 하위 번호를 지정한다. 예를 들어 `SetUnlockedTier(TechnologyTier.Tier1, 2)`는 T1-2까지 연두색, T1의 나머지는 흰색으로 표시한다. 이후 티어의 하위 항목은 '미확인'으로 표시하며 상세 조회는 막는다. 이 값은 메뉴 표시용이고 건물의 해금 상태에 영향을 주지 않는다.
- 마일스톤 메뉴를 열 때마다 마지막으로 해금한 상위 티어를 선택한다. 초기에는 Tier 0을 표시한다. 하위 항목을 모두 완료하거나 다른 티어를 둘러봐도 다음 상위 티어를 해금할 때까지 최초 선택은 유지된다.
- T1~7의 진입 마일스톤은 `IsTierEntry`가 켜져 있고 세부 순서는 0이다. 각 티어에서 첫 번째 세부 마일스톤은 티어에 진입하면 별도 납품 없이 열린다. 이 8개의 `UnlockedByDefault`는 해당 티어 안에서 적용하며 선행 관계는 그대로 유지한다.
- `Researches/`에는 Lv.0 기본 상태 7개와 연구 단계 36개가 있다. 원본에서 첫 6개 계통의 분류는 ‘미지정’이다. 표시할 때는 `DisplayName`을 사용한다. 각 단계의 `UnlockMilestone`은 연구 조건이다.
- 기존 아이템과 건물은 원본 UUID에 맞춰 재사용한다. `Buildings/Progression/`에도 공용 모델을 할당한 건물이 있으므로 참조용 여부는 폴더 대신 SO에서 확인한다. 각 건물의 `UnlockMilestone`은 CraftPlan의 `unlockTierId`가 가리키는 마일스톤 SO를 참조한다.
- 건설 구조물인 바닥·벽·기둥(BLD-0036~0038)을 제외한 38종에 건물 및 미리보기 프리팹을 연결했다. 크기와 슬롯 수는 아래의 종합 제조 플랫폼 예외를 제외하고 CraftPlan을 따른다. 화물 엘리베이터(BLD-0022)는 고정 시설로 직접 건설할 수 없다. 건설 메뉴 등록은 별도다.

| 가공 건물 번호 | 건설 및 미리보기 공용 프리팹 |
|---|---|
| BLD-0002~0007 | `PF_3x3 1in3out` |
| BLD-0008~0009 | `PF_3x2 1in1out` |
| BLD-0010~0013, BLD-0017~0018 | `PF_4x3 3in1out` |
| BLD-0014~0016 | `PF_3x3 3in1out` |

화물 입고·출고 노드는 각각 `PF_CargoInputNode`, `PF_CargoOutputNode`를 사용한다. 두 모델 모두 회전 전 서쪽에 포트 하나가 있다. 저장소와 초대형 저장소는 컨베이어 포트가 없고 화물망에 연결될 때의 용량 증가량은 각각 10,000개와 40,000개로 설정했다.

창고(통합 인벤토리)는 `BuildingPlacementManager.Warehouse`에서 조회한다. `WarehouseInventory`는 공유 `ItemDefinition`별 수량과 전체 수량을 관리한다. `Add`와 `Remove`는 실제 처리한 수량을 반환하고, `SetLimits`로 아이템별 최소 보유량과 저장 상한을 설정할 수 있다. 게임을 시작하면 창고는 비어 있다. 재고는 플레이 세션 동안 유지하고 정렬 방식은 `PlayerPrefs`에 기억한다.

현재 MainScene의 기본 용량은 엘리베이터 정의의 20,000개다. 엘리베이터 또는 연결된 대형 화물 파이프에 변이 닿는 저장소와, 그 저장소에서 변을 맞대고 이어지는 저장소의 용량을 더한다. 독립형 컨테이너는 제외한다. 용량이 줄어도 재고를 유지하며 여유가 생길 때까지 입고를 막는다. `GridSystem`의 `CargoNetwork`가 그리드 점유 변경 시 엘리베이터부터 연결된 구간을 추적해 용량과 노드 작동 여부를 함께 갱신한다.

MainScene의 기본 퀵슬롯 7번은 화물 입고 노드, 8번은 화물 출고 노드다. 엘리베이터 또는 연결된 파이프의 표면과 주변에서 가장 가까운 빈 연결 칸에 스냅된다. 컨베이어 포트는 바깥을 향하고 반대 면은 엘리베이터 또는 연결된 파이프와 변을 맞대야 한다. 다른 노드나 저장소에만 닿거나 대각선으로만 접한 칸에는 설치할 수 없다.

- 입고 노드에 컨베이어의 출력 끝을 연결한다. 창고 용량이나 아이템별 상한에 도달하면 아이템은 벨트에 남고, 여유가 생기면 입고를 재개한다.
- 출고 노드에서 시작하는 컨베이어를 설치한다. 노드를 클릭하고 **아이템 선택**을 눌러 출고할 종류를 고른다. 재고가 있는 항목이 먼저 표시되며, 재고가 없는 종류도 미리 지정할 수 있다. 선택 해제와 일시정지는 해당 노드에만 적용된다.
- 출고는 연결된 벨트가 받을 수 있을 때 한 개씩 진행한다. 벨트가 막히거나 최소 보유량에 도달하면 멈춘다. 엘리베이터와의 연결이 끊기면 해당 구간의 입출고를 중단하고 연결이 복구되면 기존 설정을 유지한 채 재개한다.

대형 화물 파이프(`BLD-0023`)는 엘리베이터나 설치된 파이프를 클릭하고 연결할 방향의 삼각형을 눌러 시작한다. 목록이나 퀵슬롯으로 선택하면 엘리베이터에서 방향을 고를 수 있다. 마우스로 9칸 단위로 길이를 조절하고 좌클릭으로 꺾을 지점을 고정한다. 더블클릭 또는 스페이스바로 경로 전체를 설치하고, Esc나 짧은 우클릭으로 취소한다.

`PF_LargeCargoPipe`는 중심 5×5칸과 방향별 5×2칸 연장부로 구성한다. 직선 한 구간은 5×9칸이다. `CargoPipePath`는 경로 전체의 점유 가능 여부를 검사하고, `CargoPipe`는 연결 방향에 따라 직선·코너·T자·십자의 모델과 점유 칸을 함께 갱신한다. 끝단의 직선 모양과 실제 연결 방향을 구분해 새 분기를 열 수 있다.

연구 건물 8종(BLD-0029~0035, BLD-0040)은 건설과 배치 미리보기에 `PF_5X5 12in`을 공유한다. 5×5 크기에 입력 12개, 출력 0개다. 회전 전 서쪽(Input_1~3)과 동쪽(Input_4~6)은 Z가 3, 2, 1인 칸에, 북쪽(Input_7~9)과 남쪽(Input_10~12)은 X가 3, 2, 1인 칸에 연결한다.

환경 안정화 장치는 `PF_EnvironmentalStabilizer`의 서쪽 중앙에 입력 1개가 있다.

### 제작법과 자원

메인 마일스톤의 제작법 94종(채굴 2종, 가공 92종)을 설비 19종에 연결했다. 채굴기는 광맥의 자원 정의에 따라 `PF_TrasherVein`에서는 트래셔를, `PF_PenguinumVein`에서는 펭귀늄 주괴를 생산한다. 두 광맥은 같은 형태를 사용하며 재질과 자원 정의가 다르다.

종합 제조 플랫폼(`BLD-9999`, `PF_IMP`)은 6×6 크기에 입력 16개이며, 완성품을 내부에 보관하므로 CraftPlan에 표시된 출력 슬롯은 사용하지 않는다. 회전 전 서쪽(Input_1~4)과 동쪽(Input_5~8)은 Z가 4, 3, 2, 1인 칸에, 북쪽(Input_9~12)과 남쪽(Input_13~16)은 X가 4, 3, 2, 1인 칸에 연결한다. 시설 정보에서 P.A.C.T.E.R. 제작법을 지정하면 재료 4종을 받아 1,800초마다 한 개를 내부에 보관한다.

## 9. 베어링 생산 라인

[게임 내 설치 순서와 검증 배치](BearingProduction.md)를 참고한다. 건설 메뉴의 기존 건물 6종으로 베어링 생산 라인을 시험할 수 있다. 비용은 SO에 기록하되 플레이 테스트에서는 차감하지 않는다.

`Miner`는 노드의 아이템을 생성하는 무입력 채굴 제작법을 선택한다. `RecipeProcessor`는 시설 정보에서 제작법을 선택하기 전까지 재료를 받지 않는다. 선택한 제작법에 쓰이는 재료만 입고하며 아이템 종류마다 한 스택을 따로 보관한다. 입력 포트 순서는 재료와 무관하다. 모든 재료와 출력 여유가 있어야 진행하며, 한 주기가 끝나면 한 회분의 재료를 동시에 소비한다.

금속 분리기 mk.1은 `RecipePerOutput`이 켜져 있다. `RecipeSelectionUI`가 출력별 선택 버튼과 회전 후 좌표, 진행률을 표시한다. 프리팹의 `Model/Output_1`부터 포트 번호순으로 강조하며, 단일 제작법 설비에는 `Model/Output`을 사용한다.

각 출력은 제작법, 진행 시간, 제품별 보관량을 따로 관리한다. 작업 시작 시 한 회분의 재료를 예약하며 같은 프레임의 요청은 출력 번호순으로 처리한다. 예약분은 완료 전까지 입력 스택에 포함된다. 재료나 출력 공간이 부족한 슬롯은 건너뛰고, 완성품은 지정 포트로만 배출한다. 제작법을 변경하면 해당 슬롯의 예약과 경과 시간만 초기화되며 재고는 유지된다.

`ItemContainer`는 왼쪽 위부터 오른쪽으로 각 행을 순서대로 확인한다. 입고할 때는 빈칸이나 같은 아이템을 더 담을 수 있는 칸 중 가장 앞선 칸을 쓴다. 출고할 때는 가장 앞에 있는 아이템부터 컨베이어로 내보낸다. 한 칸에는 아이템의 최대 스택과 슬롯 상한 중 작은 값까지 저장한다.

`PF_ContainerDetails`는 한 페이지에 5열 2행으로 최대 10칸을 표시한다. 빈칸은 위치를 유지한다. 아이콘 오른쪽 아래에 수량을 표시하며 포인터를 올리면 아이템 이름을 볼 수 있다. 10칸을 초과하는 시설은 PgUp과 PgDn으로 페이지를 전환한다.

## 10. 검증

편집 모드에서 `Tests/ProgressionVerification.cs`의 `ProgressionVerification.Run(path)`에 원본 CraftPlan 경로를 전달하면 카탈로그 순서, 상위·선행 관계, 조건, 연구 단계별 재료·효과 및 건물 참조를 대조한다.

`Tests/FactoryDefinitionVerification.cs`는 편집 모드에서 정의와 참조를 검사한다. 플레이 모드에서는 `BuildingDefinitionVerification`, `StackStorageUIVerification`, `ConveyorVerification`, `ConveyorInputDragVerification`, `BuildingCatalogVerification`으로 배치·운송·UI를 검사한다. `RecipeSelectionVerification`은 회전한 분리기에서 버튼 클릭, 미선택 입고 차단, 세 출력의 순서와 운송, 제작법 변경 시 재고 보존을 확인한다. `BearingProductionVerification`은 빈 MainScene에서 퀵슬롯으로 건물을 선택하고 배치한 뒤 시설 정보 버튼으로 제작법을 지정한다. 시간만 8배로 가속하여 트래셔 노드부터 컨테이너에 베어링 2개가 쌓일 때까지 확인한다. 완료 후 설치물을 철거한다.

## 11. 후속 구현 범위

현재 한 제작법에서 동시에 만들 수 있는 제품은 한 종류다. 강철 주괴를 만드는 합금 주조기가 없어 기어와 구동축은 외부 재료 공급이 필요하다. 연구·마일스톤 진행, 환경 위험도·안정화·건설 제한 적용, 건설 비용 차감, 저장과 불러오기는 이번 범위에서 제외했다.

## 12. 입력 기준

- 건물 하나당 한 종류의 상위 분류를 사용하고 저장 시설은 물류에 포함한다. 신규 정의의 환경 규칙은 전체 신규 건설 제한 켜짐, 채취·가공의 기존 시설 페널티 켜짐으로 시작하며 개별 설정이 가능하다.
- 사용 설비의 기준은 제작법의 Building이며 건물 쪽 목록은 역참조다. 제작법의 isDefault, 아이템의 대표 제작법, 가공 건물의 목록 표시용 추천 제작법은 독립된 의미로 보관한다.
- 세부 순서는 `subTier`를 우선한다. 환경 관련 6개는 원본 설명의 T1-5, T2-5, T3-4, T4-4, T5-4, T6-3을 사용하고, 원본에 없는 상위 참조는 비워 둔다. 표시 순서와 선행 조건은 독립적으로 읽는다.
- 연구와 안정화 단계는 Lv.0부터 연속 번호를 사용한다. 같은 단계의 동일 효과 중복은 경고한다. 배율은 양의 유한값으로 제한한다.
