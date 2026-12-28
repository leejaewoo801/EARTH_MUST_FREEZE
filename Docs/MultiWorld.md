# EARTH MUST FREEZE!! 다중 월드 구현·검증 기록

## 실행

[GameCore](../Assets/Scenes/GameCore.unity)를 열고 Play를 누른다. 지하에서 시작하며 왼쪽 위 패널로 지역을 바꾼다. 이동 중에는 건설, 카메라 조작, 추가 이동을 막는다. 패널의 건물 수는 고정 엘리베이터, 파이프와 벨트 각 칸을 포함한다. 최초 방문 전에는 0이다.

프로젝트에 기록된 에디터 버전은 **6000.7.1f1**이다. 요청서에 적힌 6.3 LTS로 버전을 내리지 않았다. 기존 [MainScene](../Assets/Scenes/MainScene.unity)은 단일 씬 확인용으로 보존했다. 빌드 목록의 첫 씬을 GameCore로 바꾸고 세 지역을 추가했다. 새 씬은 모두 Inspector 연결을 마쳤다.

## 씬과 에셋

| 새 씬 `Assets/Scenes` | 셀 범위 X, Z | 기본 위험도 | 정의 | Plane 재질 |
|---|---|---|---|---|
| GameCore | 공통 | — | WorldManager의 Regions 목록 | — |
| Underground | −50 … 49 (100×100) | 0 | RD_Underground | MAT_Underground · 청회색 |
| TestRegion01 | −100 … 99 (200×200) | 1 | RD_TestRegion01 | MAT_TestRegion01 · 녹색 |
| TestRegion02 | −150 … 149 (300×300) | 4 | RD_TestRegion02 | MAT_TestRegion02 · 적갈색 |

정의는 [Assets/ScriptableObjects/Regions](../Assets/ScriptableObjects/Regions), 재질은 [Assets/Materials/Regions](../Assets/Materials/Regions)에 있다. 세 지역의 기본 셀 크기는 1이다. 지하는 MainScene의 트래셔와 펭귀늄 패치 36칸을 재사용한다. 지상은 건설과 물류 시험용으로 비워 두었다. 기존 건물, 프리팹, 아이템, 제작법은 그대로 사용한다.

GameCore는 WorldManager, BuildingPlacementManager, GridMouseSelector, CameraRig와 Main Camera, GameUI, EventSystem, Directional Light, Global Volume을 유지한다. 각 지역의 Hierarchy는 다음과 같다.

```text
Region  (RegionScene)
├─ Plane  (MeshCollider, 기존 Ground 레이어)
├─ GridSystem
│  └─ RuntimeGrid  (건설·철거 시 표시)
├─ Resources  (지하의 기존 ResourcePatch 포함)
├─ Buildings  (실행 시 엘리베이터, 일반 건물, 파이프)
├─ Conveyors
├─ Environment
├─ CargoElevatorAnchor
└─ CameraAnchor
```

## 상태와 화면의 연결

1. GameCore가 정의별로 RegionState를 한 번 만든다. 월드가 통합 창고와 마일스톤 진행도를 소유한다. 기존 BD_CargoElevator의 개방 지역당 20,000개 규칙에 따라 초기 공용 용량은 60,000개다. 각 지역의 화물망이 연결 저장소를 포함한 자기 지역 용량만 갱신한다.
2. 이동 요청은 ID, 개방 여부, 빌드 목록, 그리드 설정, 중복을 확인한다. 건설 미리보기와 선택을 해제하고 카메라와 최근 화물망 연결을 기록한다. 기존 지역을 UnloadSceneAsync로 닫고 다음 지역을 LoadSceneAsync의 Additive 모드로 불러와 활성화한다.
3. RegionScene은 패치 생성 전에 경계를 설정한다. 자원 등록 후 첫 방문이면 엘리베이터를 설치하고 카메라 기준점을 적용한다. 재방문 시에는 기존 상태의 건물 프리팹과 현재 씬용 점유 인덱스만 다시 만든다. 실패하면 불완전한 씬을 정리하고 직전 지역 복구를 시도한다. 오류는 패널과 콘솔에 남는다.
4. 공통 Update가 Time.deltaTime으로 방문한 모든 지역을 한 번씩 진행한다. 각 지역은 생산·이송 후 화물 출고를 처리한다. 벨트는 받은 프레임에 다시 진행하지 않는다. 메뉴 일시정지와 배속이 모든 공장에 함께 적용된다. 기존 단일 씬에서는 GridSystem이 같은 계산을 호출한다.
5. 실제 철거는 GridSystem.ReleaseBuilding에서 점유와 상태를 함께 제거한다. 이동은 같은 상태를 새 셀에 등록한다. 지역 씬의 OnDestroy는 공장 데이터를 지우지 않는다. 상태에는 씬 오브젝트를 저장하지 않는다. 건물·제작법·아이템 등의 고정 정의만 에셋을 참조한다.

## 스크립트 변경 목록

### 새 파일

| `Assets/Scripts` 기준 | 역할과 주요 API |
|---|---|
| World/RegionDefinition.cs | regionId, regionName, description, sceneName, gridSize, gridOrigin, cellSize, hazardLevel, regionIcon, unlockRequirements, elevatorPosition을 정의한다. |
| World/WorldManager.cs | Travel이 요청을 검사하고 SwitchRegion, Unload, Load가 씬 교체와 복구를 담당한다. State, ActiveRegion, IsTransitioning, LastError를 공개한다. |
| World/WorldState.cs | Regions, CurrentRegionId, TryGetRegion, Warehouse, Progress를 제공한다. Tick이 각 지역을 진행하고 Count와 UpdateCapacity가 전체 월드 제한을 계산한다. |
| World/RegionState.cs | Visited, IsUnlocked, Buildings, TryGetBuilding, Resources와 카메라 위치·각도·거리, 지역 용량을 유지한다. ResourceState.TryExtract가 유한 자원량을 차감한다. |
| World/BuildingState.cs | 위치·회전·점유 셀, 포트, 가공·채굴·보관 상태, 파이프 형상과 화물 설정을 유지한다. TryPushOne, Receive, DispatchCargo가 물류를 처리한다. BeltState가 스택과 이동 시간을 관리한다. |
| World/RegionScene.cs | ApplyLayout, Populate, Restore로 Plane 크기, 첫 배치, 재방문 복원을 처리한다. ParentFor가 건물과 벨트를 구분한다. |
| UI/RegionDebugUI.cs | 기존 GameUI의 폰트와 MenuElements를 사용해 이동 버튼, 현재 지역과 씬, 위험도, 그리드, 건물 수, 진행 상태를 표시한다. |

### 기존 파일

| 파일 | 변경 내용 |
|---|---|
| Grid/GridSystem.cs, Grid/GridMouseSelector.cs | Bind로 현재 그리드를 연결한다. Track과 ReleaseBuilding이 상태 점유를 갱신하고 SyncCargo가 점유 변경 시 연결 결과를 저장한다. 월드 건설 한도는 다른 지역까지 합산한다. |
| Camera/FactoryCameraController.cs | SaveCamera, RestoreCamera가 지역별 피벗 위치, pitch, yaw, distance를 기록·복원한다. |
| Buildings/BuildingPlacementManager.cs | BindRegion으로 그리드, 표시 메시, 엘리베이터를 교체한다. TravelBlocked를 메뉴 입력 잠금과 분리했다. |
| Buildings/BuildingInstance.cs | Initialize로 새 상태를 만들고 Bind로 기존 상태를 연결한다. Relocate가 이동 후 포트와 점유를 갱신한다. |
| Buildings/Miner.cs, Buildings/RecipeProcessor.cs, Buildings/ItemContainer.cs | 기존 계산을 같은 파일의 MiningState, ProcessorState, ContainerState로 옮겼다. 내부 스택, 미선택 제품, 공유 재료 예약과 슬롯별 진행 시간을 유지한다. |
| Buildings/Conveyor.cs | Configure가 방향을 상태에 반영하고 LateUpdate에서 아이템 위치와 회전을 그린다. |
| Buildings/CargoNetwork.cs, Buildings/CargoNode.cs, Buildings/CargoPipe.cs | 기존 연결 탐색을 재사용한다. 노드 선택 품목·일시정지, 파이프 중심·연결·실점유를 복원한다. |
| Buildings/ResearchFacility.cs, Resources/ResourceNode.cs | Deliver로 동일한 주문 및 잉여 납품 규칙을 적용한다. EnsureRegistered로 광맥 상태를 해당 셀의 View에 연결한다. |

[Tests/MultiWorldVerification.cs](../Tests/MultiWorldVerification.cs)를 추가했다. 기존 BuildingDefinitionVerification, CentralTechnologyVerification, ConveyorInputDragVerification, ConveyorVerification, StackStorageUIVerification은 이전 컴포넌트의 비공개 필드를 직접 조작하던 부분을 새 상태 또는 현재 상세 패널에 맞췄다. 빌드 순서는 [EditorBuildSettings.asset](../ProjectSettings/EditorBuildSettings.asset)에 있다.

## Inspector와 지역 추가

1. TestRegion01 씬과 RD_TestRegion01을 각각 복제한다. 정의는 Create → Factory → Region으로 새로 만들 수도 있다. 고유한 regionId와 sceneName, 표시 이름, 위험도, 그리드 크기·최소 셀·셀 크기, 엘리베이터 중심 셀을 정한다. sceneName은 확장자를 뺀 씬 파일명이다.
2. 새 지역 루트의 RegionScene.definition에 정의를 연결한다. GridSystem, RuntimeGrid, 각 부모와 기준점 참조를 확인한다. GridSystem의 직렬화된 경계는 플레이 시 정의로 덮어쓴다. 그리드 경계와 엘리베이터 7×7 영역은 서로 맞아야 한다. CameraAnchor의 위치와 X·Y 회전이 첫 화면을 결정하며 초기 거리는 GameCore의 CameraRig 설정을 따른다.
3. 새 재질을 Plane에 적용한다. Plane의 X·Z 배율은 각각 셀 수 × 셀 크기 ÷ 10이다. 위치는 최소 셀 모서리에서 전체 폭과 깊이의 절반을 더해 계산한다. 지형으로 교체할 때는 Plane 참조를 비우고 기존 마우스 선택 레이어의 Collider를 제공한다. 현재 건설은 수평 그리드를 전제로 한다.
4. 필요하면 Resources 아래에 ResourcePatch를 배치하고 지역 GridSystem과 광맥 프리팹을 연결한다. GameCore의 WorldManager.regions에 정의를 추가하고 빌드 씬 목록에 새 씬을 활성화한다. 시작 지역은 startRegion에서 지정한다. 이동 버튼은 등록 목록에서 자동 생성된다.

## 실제 검증

Unity 6000.7.1f1 에디터에서 컴파일에 성공했다. 최종 콘솔의 현재 오류와 경고는 모두 0건이었다. 초기 씬 생성 중 빠진 정의 참조를 다시 연결한 뒤 새 플레이 세션으로 검증했다.

| 플레이 모드 검사 | 결과 |
|---|---|
| MultiWorldVerification | 115개 통과. 세 지역 두 바퀴, 활성 씬과 이전 씬 해제, 공통 매니저 단일성, 중복 요청·건설 차단, 경계와 Raycast, 같은 좌표 독립 설치, 점유·자원·파이프 복원을 확인했다. |
| 지하가 언로드된 동안의 생산 | 최종 실행에서 게임 시간 15.002초에 원료 15개가 채굴됐다. 철 주괴 1개가 완성되고 다음 작업은 약 19.8% 진행됐다. 벨트·채굴기·가공기 잔량과 소비량의 합이 채굴량과 일치했다. 별도 입고 벨트의 아이템 1개는 창고에 한 번만 들어왔다. |
| 일시정지 왕복 | 지하의 8개 시설과 제작 진행도, 완성품, 입고 재고가 그대로 유지됐다. |
| 추가 조작 검증 | UI Raycast와 클릭 이벤트로 이동했다. 컨테이너 안의 아이템 123개, 카메라 각도 45°·32°, 거리 25, Tier7과 중앙 센터의 월드 설치 한도가 유지됐다. |
| 실패 복구 | 플레이 중 목적지의 RuntimeGrid 참조를 임시로 끊었다. 경고를 표시하고 Underground로 복구했으며 건물 수와 입력 가능 상태가 유지됐다. |
| 기존 기능 | 컨베이어 1,888개, 입력·드래그 510개, 스택·창고 UI 183개, 건물 정의 2,607개, 중앙기술센터 139개, 화물 흐름 66개 검사 통과. 화물 흐름은 Tier7을 연 뒤 빈 지상 지역에서 창고를 비우고 실행했다. |
| MainScene 회귀 | 경계 9개, 철거 28개, 컨베이어 1,888개, 중앙기술센터 139개 검사 통과. 마지막 검사는 36개 마일스톤과 Tier7까지 확인했다. |

새 GameCore 플레이 세션에서 Underground가 열린 후 프로젝트 루트에서 다음 명령을 실행하면 다중 월드 검증을 반복할 수 있다. 테스트 시설은 플레이 세션에만 남는다.

```powershell
unity command script run -- --file Tests/MultiWorldVerification.cs --timeout 90000
```

## 범위와 남은 작업

- 게임 종료 시 상태는 사라진다. 저장·불러오기, 환경 효과·생산 페널티, 안정화 장치, 비상 가동, 실제 지형과 자원 분포, 최종 지역 UI는 이번 범위에서 제외했다.
- [기획 문서](https://docs.google.com/document/d/1MxJRa4tv_oW6FFKk5NndPzE35C_e7BZAGUGuaLXRTxY/edit?tab=t.0#heading=h.cu71hv2h2fqn), [SO 이름 시트](https://docs.google.com/spreadsheets/d/1hVNCWGujGEtaF8UKKSrmf5bg6RVyc1rRM1mFWz6To_0/edit?gid=1826131401#gid=1826131401), 메인 마일스톤.craftplan의 일회성 방호복 납품 기획을 참고했다. 납품 수량이 미정이므로 unlockRequirements를 비웠고 지금은 전 지역이 개방된다. 지역 간 전용 화물 운송 규칙은 미정이며 기존 통합 창고를 사용한다.
- 건물과 벨트는 방문한 모든 지역에서 매 프레임 계산한다. 대규모 공장 부하, 별도 플레이어 빌드, Unity 6.3 환경은 검증하지 않았다. 디버그 패널은 현재 세 지역 기준이며 지역이 많아지면 스크롤이 필요하다.

### 검증 도구 참고 문서

Unity CLI의 `integration-advanced.md`, `build-run-test.md`, `projects-templates.md`, `playmode-verification-loop.md`와 설치된 Pipeline 패키지의 `connectivity.md`, `commands/scripts.md`, `build-and-compilation.md`, `scenes.md`, `gameobjects-and-components.md`, `assets-and-files.md`, `runtime.md`, `editor-lifecycle-and-observability.md`, `capture.md`를 참고했다. UI는 uGUI의 `UIBasicLayout.md`, `class-RectTransform.md`, `TextMeshPro/index.md`, `EventSystem.md`, `InputModules.md`, `script-GraphicRaycaster.md`를 확인했다.

