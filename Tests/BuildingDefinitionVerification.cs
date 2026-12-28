// Unity Pipeline 플레이 모드용. 에셋은 복제본만 편집하며 임시 건물은 실행 후 제거한다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BuildingDefinitionVerification
{
    private static int checks;
    private static GameObject root;
    private static GridSystem grid;
    private static BuildingDetailsUI details;
    private static BuildingPlacementManager manager;
    private static readonly List<Object> copies = new();
    private static LogisticsBuildingDefinition belt;
    private static ItemDefinition trasher, ingot;

    public static object Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("플레이 모드가 필요합니다.");
        checks = 0;
        details = Object.FindAnyObjectByType<BuildingDetailsUI>();
        try
        {
            root = new GameObject("건물 정의 테스트");
            root.transform.position = new Vector3(3000, 0, 3000);
            grid = root.AddComponent<GridSystem>();
            manager = root.AddComponent<BuildingPlacementManager>();
            manager.enabled = false;
            Set(manager, "gridSystem", grid);
            Set(manager, "mouseSelector", Object.FindAnyObjectByType<GridMouseSelector>());
            belt = Asset<LogisticsBuildingDefinition>("Buildings/BD_ConveyorBelt");
            trasher = Asset<ItemDefinition>("Items/ID_Trasher");
            ingot = Asset<ItemDefinition>("Items/ID_IronIngot");
            CheckAssets();
            CheckModels();
            CheckProductionRecipes();
            CheckRotation();
            CheckWarehouse();
            CheckMachines();
            return new { passed = true, checks };
        }
        finally
        {
            details.ClearSelection();
            if (manager != null) manager.ExitCurrentMode();
            Object.DestroyImmediate(root);
            foreach (Object copy in copies) Object.DestroyImmediate(copy);
            copies.Clear();
        }
    }

    private static void CheckAssets()
    {
        Check(typeof(BuildingDefinition).IsAbstract && !typeof(BuildingDefinition).IsDefined(typeof(CreateAssetMenuAttribute)), "추상 부모");
        var menus = new Dictionary<Type, string> {
            {typeof(ProductionBuildingDefinition), "Production Building"},
            {typeof(ProcessingBuildingDefinition), "Processing Building"},
            {typeof(LogisticsBuildingDefinition), "Logistics Building"},
            {typeof(StorageBuildingDefinition), "Storage Building"},
            {typeof(ResearchBuildingDefinition), "Research Building"},
            {typeof(InfrastructureBuildingDefinition), "Infrastructure Building"},
            {typeof(StructureBuildingDefinition), "Structure Building"}
        };
        foreach (var entry in menus)
        {
            Check(entry.Key.GetCustomAttribute<CreateAssetMenuAttribute>().menuName == "Factory/Buildings/" + entry.Value, "생성 메뉴");
            var definition = (BuildingDefinition)ScriptableObject.CreateInstance(entry.Key);
            copies.Add(definition);
            var fields = new SerializedObject(definition);
            Check((fields.FindProperty("inputPorts") != null) == (definition is InputOutputBuildingDefinition or ResearchBuildingDefinition), "입력 직렬화 필드");
            Check((fields.FindProperty("outputPorts") != null) == (definition is not (StructureBuildingDefinition or ResearchBuildingDefinition)), "출력 직렬화 필드");
            Check((fields.FindProperty("requiredResource") != null) == (definition is ProductionBuildingDefinition), "자원 조건");
            Check((fields.FindProperty("capacity") != null) == (definition is StorageBuildingDefinition), "저장 용량");
            Check(definition.TryValidatePorts(out _), "초기 포트 유효성");
        }
        var catalog = Asset<BuildingCatalog>("UI/BuildingCatalog");
        var bar = Object.FindAnyObjectByType<HotbarUI>();
        for (int i = 0; i < 6; i++)
        {
            var d = catalog.Entries[i].building;
            Check(d != null && d == bar.Slots[i].Building && d.BuildingPrefab != null && d.PreviewPrefab != null, "카탈로그 및 핫바 참조");
        }

        var structure = copies.OfType<StructureBuildingDefinition>().Single();
        var model = new GameObject("바닥", typeof(BuildingInstance));
        model.transform.SetParent(root.transform);
        Set(structure, "buildingPrefab", model);
        Set(structure, "size", new Vector2Int(2, 1));
        manager.EnterBuildMode(structure);
        Check(manager.IsBuildMode && manager.SelectedBuilding == structure, "구조물 선택");
        var args = new object[] { new GridPosition(1, 1), new Vector2Int(1, 2), 1, null };
        Check((bool)Call(manager, "TryPlaceBuilding", args), "구조물 회전 배치");
        var placed = (BuildingInstance)args[3];
        Check(!placed.HasInput && !placed.HasOutput && !placed.AcceptsFrom(new GridPosition(0, 1)), "무포트 구조물");
        details.SelectBuilding(placed);
        Check(details.IsOpen && details.GetComponentInChildren<ProductionDetailsUI>() == null &&
            Field<TMPro.TMP_Text>(details.GetComponentInChildren<FacilityDetailsUI>(), "ports").text == "", "구조물 세부정보");
        details.ClearSelection();
        Check(grid.TryRemoveBuilding(new GridPosition(1, 2), out var removed) && grid.CanPlace(placed.Origin, placed.Size), "구조물 철거");
        Object.DestroyImmediate(removed);
        manager.ExitCurrentMode();

        // 같은 벨트 프리팹이 신규 물류 정의에서도 경로 모드로 진입하고 설치되는지 확인한다.
        var logistics = copies.OfType<LogisticsBuildingDefinition>().Single(d => d is not StorageBuildingDefinition);
        Set(logistics, "logisticsType", LogisticsType.Conveyor);
        Set(logistics, "buildingPrefab", belt.BuildingPrefab);
        Set(logistics, "previewPrefab", belt.PreviewPrefab);
        manager.EnterBuildMode(logistics);
        var start = new GridPosition(1, 1);
        var end = new GridPosition(2, 1);
        Field<ConveyorPath>(manager, "conveyorPath").Begin(start);
        Call(manager, "UpdateConveyorPlacement", end);
        Check(manager.IsDrawingConveyor && manager.ConveyorPreviewCells.Count == 2, "신규 물류 벨트 미리보기");
        Check(manager.TryCompleteConveyor(), "신규 물류 벨트 설치");
        foreach (var cell in new[] { start, end })
        {
            Check(grid.TryRemoveBuilding(cell, out var segment) && segment.GetComponent<BuildingInstance>().Definition == logistics,
                "신규 물류 벨트 참조와 철거");
            Object.DestroyImmediate(segment);
        }
        manager.ExitCurrentMode();
    }

    private static void CheckModels()
    {
        var buildings = AssetDatabase.FindAssets("t:BuildingDefinition", new[] { "Assets/ScriptableObjects/Buildings" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<BuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .ToDictionary(d => d.ID);
        // 바닥, 벽, 기둥(BLD-0036~0038)은 건설 구조물로 별도 관리한다.
        foreach (int id in Enumerable.Range(1, 35).Concat(new[] { 39, 40, 9999 }))
        {
            var d = buildings[$"BLD-{id:0000}"];
            Check(d.BuildingPrefab && d.PreviewPrefab && d.GetValidationError() == null, d.ID + " 모델 연결");
            manager.EnterBuildMode(d);
            Check(manager.IsBuildMode == (id != 22 && id != 23), d.ID + " 직접 건설 가능 여부");
            if (id == 23)
                Check(d.Size == new Vector2Int(5, 9) && d.BuildingPrefab.TryGetComponent<CargoPipe>(out _) &&
                    !grid.CanPlaceBuilding(new GridPosition(5, 5), d.Size, d, out _), "화물 파이프는 연결점에서만 설치");
            Check(Field<bool>(manager, "selectedConveyor") == (id == 19), d.ID + " 벨트 경로 모드");
            if (manager.IsBuildMode) Call(manager, "GetPreview", 0);
            manager.ExitCurrentMode();

            for (int turn = 0; turn < 4; turn++)
            {
                var building = Place(d, new GridPosition(5, 5), turn);
                var markers = building.GetComponentsInChildren<Transform>(true);
                if (d is ProcessingBuildingDefinition processing)
                    Check(building.GetComponent<RecipeProcessor>().SlotCount == (processing.RecipePerOutput ? d.OutputPorts.Count : 1),
                        d.ID + " 제작 슬롯");
                else Check(!building.TryGetComponent<RecipeProcessor>(out _), d.ID + " 비가공 건물");
                if (turn == 0)
                {
                    details.SelectBuilding(building);
                    Check(details.IsOpen && details.SelectedBuilding == building, d.ID + " 시설 정보");
                    details.ClearSelection();
                }
                CheckPorts("Input", building.InputPortCount, building.GetInputPort);
                CheckPorts("Output", building.OutputPortCount, building.GetOutputPort);
                Object.DestroyImmediate(building.gameObject);

                void CheckPorts(string prefix, int count, Func<int, PlacedBuildingPort> getPort)
                {
                    if (d is LogisticsBuildingDefinition && d is not StorageBuildingDefinition) prefix += "Point";
                    for (int i = 0; i < count; i++)
                    {
                        string name = count == 1 ? prefix : $"{prefix}_{i + 1}";
                        var port = getPort(i);
                        Vector3 point;
                        if (d is StorageBuildingDefinition { IsContainer: true })
                        {
                            // 컨테이너는 하나의 메시가 양쪽 입출구를 가로지른다.
                            var through = markers.Single(t => t.name == "Input");
                            point = through.TransformPoint(Vector3.right * (prefix == "Input" ? -0.5f : 0.5f));
                        }
                        else point = markers.Single(t => t.name.Equals(name, StringComparison.OrdinalIgnoreCase)).position;
                        Vector3 offset = point - grid.GetCellCenterWorldPosition(port.Cell);
                        offset.y = 0;
                        Vector3 direction = ConveyorGeometry.ToVector(port.Direction);
                        Check(Vector3.Dot(offset, direction) > 0 && Vector3.Cross(offset, direction).magnitude < 0.001f,
                            $"{d.ID} {turn * 90}도 {name} 모델과 포트 방향");
                    }
                }
            }
        }
    }

    private static void CheckProductionRecipes()
    {
        var recipes = AssetDatabase.FindAssets("t:ProcessingRecipeDefinition", new[] { "Assets/ScriptableObjects/Recipes" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<ProcessingRecipeDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .ToDictionary(r => r.ID);
        var origin = new GridPosition(5, 5);
        foreach (var (vein, code) in new[] { ("Trasher", "RCP-0001"), ("Penguinum", "RCP-0002") })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Resources/PF_{vein}Vein.prefab");
            var node = Object.Instantiate(prefab, root.transform).GetComponent<ResourceNode>();
            node.Initialize(grid, origin);
            Call(node, "Start");
            var d = recipes[code].Building;
            Check(grid.CanPlaceBuilding(origin, d.Size, d, out var found) && found == node, vein + " 광맥 배치");
            var miner = Place(d, origin, 0, node).GetComponent<Miner>();
            Check(miner.Recipe == recipes[code] && miner.OutputItem == node.Definition.ExtractedItem, vein + " 자동 선택");
            Call(miner.GetComponent<BuildingInstance>().State, "Tick", miner.Recipe.ProcessingTime);
            Check(miner.StoredAmount == miner.Recipe.OutputAmount, vein + " 채굴");
            Object.DestroyImmediate(miner.gameObject);
            Object.DestroyImmediate(node.gameObject);
        }

        foreach (var recipe in recipes.Values.Where(r => r.Category != RecipeCategory.Mining))
        {
            bool platform = recipe.ID == "RCP-1004";
            for (int turn = 0; turn < (platform ? 4 : 1); turn++)
            {
                var d = recipe.Building;
                Check(d.SupportsRecipe(recipe) && recipe.CanProcess, recipe.ID + " 제작법 연결");
                var building = Place(d, origin, turn);
                var machine = building.GetComponent<RecipeProcessor>();
                if (platform)
                {
                    Check(d.ID == "BLD-9999" && building.InputPortCount == 16 && !building.HasOutput &&
                        machine.SlotCount == 1, "종합 제조 플랫폼 16입력, 내부 보관");
                    details.SelectBuilding(building);
                    Check(!Field<TMPro.TMP_Text>(details.GetComponentInChildren<FacilityDetailsUI>(), "ports").text.Contains("출력"), "가상 출력 포트 없음");
                    void Select(string name) => details.GetComponentsInChildren<UnityEngine.UI.Button>()
                        .Single(b => b.name == name).onClick.Invoke();
                    Select("RecipeSlot1");
                    Select("RecipeOption1");
                    Check(machine.Recipe == recipe, "시설 정보에서 P.A.C.T.E.R. 선택");
                }
                else Check(machine.TrySelectRecipe(0, recipe), recipe.ID + " 선택");
                for (int i = 0; i < recipe.Inputs.Count; i++)
                {
                    var input = recipe.Inputs[i];
                    // 플랫폼은 회전마다 다른 면으로 4종을 입고해 모든 입력을 확인한다.
                    int portIndex = platform ? turn * 4 + i : i;
                    var cell = building.GetInputPort(portIndex).AdjacentCell;
                    Check(machine.TryReceive(input.Item, input.Amount, cell) == input.Amount, recipe.ID + " 재료 입고");
                }
                // 실제 제작 시간과 에셋을 바꾸지 않고 해당 시간만큼 한 번 진행한다.
                Call(building.State, "Tick", recipe.ProcessingTime);
                Check(machine.Inputs.All(b => b.IsEmpty) && machine.GetOutput(0).Item == recipe.OutputItem &&
                    machine.OutputAmount == recipe.OutputAmount, recipe.ID + " 재료 소모 및 생산");
                if (platform)
                {
                    Call(building.State, "Tick", Time.deltaTime);
                    Check(machine.OutputAmount == 1 && Field<TMPro.TMP_Text>(details.GetComponentInChildren<ProductionDetailsUI>(), "outputCaption").text.Contains("내부 보관"),
                        "완성품 내부 보관");
                    details.ClearSelection();
                }
                Object.DestroyImmediate(building.gameObject);
            }
        }
    }

    private static void CheckRotation()
    {
        // 수식과 독립적으로 프리팹 중심을 기준으로 실제 Unity 회전을 적용해 모든 외곽 면과 비교한다.
        var origin = new GridPosition(4, 7);
        foreach (var size in new[] { Vector2Int.one, new Vector2Int(2, 1), new Vector2Int(2, 2), new Vector2Int(3, 3), new Vector2Int(2, 3) })
        for (int turn = 0; turn < 4; turn++)
        {
            var rotated = turn % 2 == 0 ? size : new Vector2Int(size.y, size.x);
            Vector3 center = grid.GetBuildingCenterWorldPosition(origin, rotated);
            Quaternion yaw = Quaternion.Euler(0, 90 * turn, 0);
            for (int x = 0; x < size.x; x++)
            for (int z = 0; z < size.y; z++)
            foreach (GridDirection face in Enum.GetValues(typeof(GridDirection)))
            {
                var local = new BuildingPort(x, z, face);
                Vector3 offset = new Vector3(x + 0.5f - size.x / 2f, 0, z + 0.5f - size.y / 2f);
                Vector3 outside = offset + ConveyorGeometry.ToVector(face);
                bool onEdge = Mathf.Abs(outside.x) > size.x / 2f || Mathf.Abs(outside.z) > size.y / 2f;
                Check(local.IsValid(size) == onEdge, "경계 검사");
                if (!onEdge) continue;
                var actual = local.Resolve(origin, size, turn);
                Check(actual.Cell == grid.GetGridPosition(center + yaw * offset) &&
                    actual.AdjacentCell == grid.GetGridPosition(center + yaw * outside), "중심 회전과 일치");
            }
        }
    }

    private static void CheckWarehouse()
    {
        var d = Copy<StorageBuildingDefinition>("Container");
        Set(d, "buildingName", "다중 포트 창고");
        Set(d, "size", new Vector2Int(3, 3));
        Set(d, "capacity", 2);
        Set(d, "inputPorts", new BuildingPort[] { new(0, 0, GridDirection.West), new(0, 2, GridDirection.West),
            new(1, 0, GridDirection.South), new(1, 2, GridDirection.North) });
        Set(d, "outputPorts", new BuildingPort[] { new(2, 0, GridDirection.East), new(2, 2, GridDirection.East),
            new(2, 0, GridDirection.South), new(2, 2, GridDirection.North) });
        Check(d.TryValidatePorts(out _), "4입력 4출력");
        var other = Place(d, new GridPosition(14, 14), 0).GetComponent<ItemContainer>();
        for (int turn = 0; turn < 4; turn++)
        {
            var building = Place(d, new GridPosition(6, 6), turn);
            var storage = building.GetComponent<ItemContainer>();
            var arrows = new GameObject("미리보기").AddComponent<PlacementDirectionIndicators>();
            arrows.transform.SetParent(root.transform);
            arrows.Initialize(null, 8);
            arrows.ShowBuilding(grid, d, building.Origin, turn, true);
            Check(arrows.GetComponentsInChildren<MeshRenderer>().Length == 8, "삼각형 8개");
            for (int i = 0; i < 8; i++)
            {
                bool input = i < 4;
                var port = input ? building.GetInputPort(i) : building.GetOutputPort(i - 4);
                var arrow = arrows.transform.GetChild(i);
                Check(grid.GetGridPosition(arrow.position) == port.AdjacentCell &&
                    Vector3.Dot(arrow.right, ConveyorGeometry.ToVector(port.Direction)) * (input ? -1 : 1) > 0.99f, "표시 방향과 연결 칸");
                if (input)
                {
                    var side = GridDirectionUtility.Opposite(port.Direction);
                    object[] find = { port.AdjacentCell, port.Direction, side, null };
                    Check((bool)Call(manager, "TryGetAdjacentInput", find) && (GridDirection)find[3] == side, "입력 자동 연결");
                    Check(storage.TryReceive(i == 1 ? ingot : trasher, 1, port.AdjacentCell) == 1, "모든 입력 허용");
                }
                else
                {
                    object[] find = { port.AdjacentCell, null };
                    Check((bool)Call(manager, "TryGetAdjacentOutput", find) && (GridDirection)find[1] == port.Direction, "출력 자동 연결");
                    Check(storage.TryReceive(trasher, 1, port.AdjacentCell) == 0, "출력에서 역입력 거부");
                }
            }
            var gap = new BuildingPort(0, 1, GridDirection.West).Resolve(building.Origin, d.Size, turn);
            Check(storage.TryReceive(trasher, 1, gap.AdjacentCell) == 0, "같은 면 사이의 포트 없는 칸 거부");
            Check(storage.Slots[0].Amount == 3 && storage.Slots[1].Amount == 1 && other.StoredAmount == 0, "스택 병합 및 인스턴스 격리");
            details.SelectBuilding(building);
            Check(details.StorageSlots.Count(s => s.gameObject.activeSelf) == 2, "소형 창고 UI");
            Check(Field<TMPro.TMP_Text>(Field<ContainerDetailsUI>(details, "containerPanel"), "title").text == d.BuildingName, "같은 창고 프리팹의 개별 건물명");
            details.ClearSelection();
            Call(building.State, "Tick", Time.deltaTime);
            Check(storage.StoredAmount == 4, "연결 전 보존");
            // 출력 하나씩만 연결하여 순번에 관계없이 각 포트가 독립적으로 운송하는지 검사한다.
            var sequence = new[] { trasher, trasher, trasher, ingot };
            for (int i = 0; i < 4; i++)
            {
                var port = building.GetOutputPort(3 - i);
                Conveyor receiver = Place(belt, port.AdjacentCell, (int)port.Direction).GetComponent<Conveyor>();
                receiver.Configure(GridDirectionUtility.Opposite(port.Direction), port.Direction);
                Call(building.State, "Tick", Time.deltaTime);
                Check(receiver.CurrentItem == sequence[i] && storage.StoredAmount == 3 - i, "슬롯 번호 순서와 철거 후 재연결");
                Call(building.State, "Tick", Time.deltaTime);
                Check(storage.StoredAmount == 3 - i, "막힌 출력은 수량 불변");
                Object.DestroyImmediate(receiver.gameObject);
            }
            Object.DestroyImmediate(arrows.gameObject);
            Object.DestroyImmediate(building.gameObject);
        }
        Object.DestroyImmediate(other.gameObject);
        Set(d, "capacity", 31);
        var large = Place(d, new GridPosition(5, 5), 0);
        var inventory = large.GetComponent<ItemContainer>();
        Check(inventory.TryReceive(trasher, int.MaxValue, large.GetInputPort(0).AdjacentCell) == 31 * trasher.MaxStack, "가변 용량 및 스택 상한");
        details.SelectBuilding(large);
        Field<ContainerDetailsUI>(details, "containerPanel").ChangePage(3);
        Check(details.StorageSlots.Count(s => s.gameObject.activeSelf) == 1 && details.StorageSlots[0].Amount == trasher.MaxStack, "31번째 칸 조회");
        details.ClearSelection();
        Object.DestroyImmediate(large.gameObject);
        Set(d, "inputPorts", new BuildingPort[] { new(2, 0, GridDirection.East) });
        Check(!d.TryValidatePorts(out _), "입출력 중복 거부");
        Set(d, "inputPorts", new BuildingPort[] { new(-1, 0, GridDirection.West) });
        Check(!d.TryValidatePorts(out _), "범위 밖 거부");
    }

    private static void CheckMachines()
    {
        var miner = Copy<ProductionBuildingDefinition>("Miner");
        Set(miner, "outputPorts", new BuildingPort[] { new(0, 0, GridDirection.East), new(0, 0, GridDirection.North) });
        Check(miner.OutputPorts.Count == 2 && miner.InputPorts.Count == 0 && miner.TryValidatePorts(out _), "채굴기 2출력");
        var pos = new GridPosition(5, 5);
        Check(!grid.CanPlaceBuilding(pos, miner.Size, miner, out _), "채굴기 자원 조건 유지");
        var node = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Resources/PF_TrasherVein.prefab"), root.transform).GetComponent<ResourceNode>();
        node.Initialize(grid, pos);
        // 한 프레임 안에서 실행하는 검사이므로 다음 프레임에 일어날 노드 등록을 먼저 실행한다.
        Call(node, "Start");
        Check(grid.CanPlaceBuilding(pos, miner.Size, miner, out var found) && found == node, "트래셔 노드에 배치 허용");
        var source = Place(miner, pos, 1, node);
        var separator = Copy<ProcessingBuildingDefinition>("MetalSeparatorMk1");
        Set(separator, "size", new Vector2Int(2, 2));
        Set(separator, "outputPorts", new[] { new BuildingPort(1, 0, GridDirection.East) });
        var recipe = Object.Instantiate(separator.DefaultRecipe);
        copies.Add(recipe);
        Set(recipe, "building", separator);
        Set(separator, "supportedRecipes", new[] { recipe });
        Set(separator, "recipe", recipe);
        Set(separator, "inputPorts", new BuildingPort[] { new(0, 0, GridDirection.South), new(0, 1, GridDirection.North), new(0, 1, GridDirection.West) });
        Check(separator.TryValidatePorts(out _) && separator.OutputPorts.Count == 1, "3입력 1출력");
        var sink = Place(separator, new GridPosition(6, 4), 0);
        var buffer = Field<ItemBuffer>(source.GetComponent<Miner>(), "outputBuffer");
        buffer.Add(trasher, 2);
        Check(!source.TryPushOne(buffer) && buffer.Amount == 2, "제작법 미선택 시 입고 거부");
        Check(sink.GetComponent<RecipeProcessor>().TrySelectRecipe(0, recipe), "분리기 제작법 지정");
        Check(source.TryPushOne(buffer) && sink.GetComponent<RecipeProcessor>().Inputs[0].Amount == 1 && buffer.Amount == 1, "두 번째 출력과 세 번째 입력 연결");
        Check(sink.GetComponent<RecipeProcessor>().TryReceive(trasher, 1, new GridPosition(5, 4)) == 0, "가공기 잘못된 입력 칸 거부");

        // 실제 모니터가 현재 제작법의 아이템 이름과 수량을 읽을 수 있어야 한다.
        var monitor = Object.FindAnyObjectByType<ProductionMonitorUI>(FindObjectsInactive.Include);
        Call(monitor, "RefreshUI");
        string summary = Field<TMPro.TMP_Text>(monitor, "statusText").text;
        Check(summary.Contains(trasher.ItemName + " 1/") && summary.Contains(ingot.ItemName + " 0/"), "생산 통계 UI");

        // 주괴 한 개에는 트래셔 두 개가 필요하므로 한 개만으로 진행할 수 없다.
        var processor = sink.GetComponent<RecipeProcessor>();
        Call(sink.State, "Tick", Time.deltaTime);
        Check(processor.ProcessingProgress == 0 && processor.Inputs[0].Amount == 1 &&
            processor.OutputAmount == 0, "투입량이 부족하면 대기");
        Object.DestroyImmediate(sink.gameObject);
        Set(separator, "inputPorts", new BuildingPort[] { new(0, 0, GridDirection.West) });
        Set(separator, "outputPorts", new BuildingPort[] { new(1, 0, GridDirection.East), new(1, 1, GridDirection.East), new(1, 1, GridDirection.North) });
        Check(separator.TryValidatePorts(out _) && separator.OutputPorts.Count == 3, "1입력 3출력");
    }

    private static BuildingInstance Place(BuildingDefinition definition, GridPosition origin, int steps, ResourceNode node = null)
    {
        var size = definition.GetRotatedSize(steps);
        var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(origin, size), Quaternion.Euler(0, steps * 90, 0), root.transform);
        Check(grid.TryOccupy(origin, size, go), "테스트 건물 점유");
        var building = go.GetComponent<BuildingInstance>();
        building.Initialize(grid, definition, origin, size, steps, node);
        return building;
    }

    private static T Asset<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/ScriptableObjects/" + path + ".asset");
    private static T Copy<T>(string name) where T : BuildingDefinition
    {
        var copy = Object.Instantiate(Asset<T>("Buildings/BD_" + name));
        copies.Add(copy);
        return copy;
    }
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Field<T>(object obj, string field) => (T)obj.GetType().GetField(field, Flags).GetValue(obj);
    private static void Set(object obj, string name, object value)
    {
        for (Type t = obj.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) { f.SetValue(obj, value); return; }
        }
        throw new MissingFieldException(name);
    }
    private static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Flags).Invoke(obj, args);
    private static void Check(bool condition, string label)
    {
        checks++;
        if (!condition) throw new Exception($"검사 {checks} 실패 {label}");
    }
}
