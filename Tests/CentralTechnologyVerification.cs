// Unity Pipeline에서 새 MainScene 플레이 직후 실행한다. 플레이 종료 시 테스트 진행도는 폐기된다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class CentralTechnologyVerification
{
    public static async Task<object> Run()
    {
        var grid = Object.FindAnyObjectByType<GridSystem>();
        var details = Object.FindAnyObjectByType<BuildingDetailsUI>();
        var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/ScriptableObjects/ProgressionCatalog.asset");
        var progress = grid.Progress;
        if (!Application.isPlaying || progress?.Selected?.DisplayName != "기초 금속 가공")
            throw new Exception("새 MainScene을 플레이한 뒤 실행하세요.");
        int checks = 0;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception(reason);
            checks++;
        }
        BuildingInstance Place(BuildingDefinition definition, GridPosition origin)
        {
            var size = definition.Size;
            Check(grid.CanPlaceBuilding(origin, size, definition, out _), "배치 " + definition.name);
            var go = Object.Instantiate(definition.BuildingPrefab,
                grid.GetBuildingCenterWorldPosition(origin, size), Quaternion.identity);
            Check(grid.TryOccupy(origin, size, go), "점유 " + definition.name);
            var instance = go.GetComponent<BuildingInstance>();
            instance.Initialize(grid, definition, origin, size, 0, null);
            return instance;
        }
        async Task Click(string name)
        {
            int frame = Time.frameCount;
            while (Time.frameCount <= frame + 1) await Task.Delay(10);
            Canvas.ForceUpdateCanvases();
            var go = GameObject.Find("MilestoneDelivery/" + name);
            Check(go != null && go.GetComponent<Button>().interactable, name + " 활성화");
            var rect = (RectTransform)go.transform;
            var data = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Check(hits.Count > 0 && hits[0].gameObject == go, name + " 클릭 영역");
            ExecuteEvents.Execute(go, data, ExecuteEvents.pointerClickHandler);
        }
        var def = catalog.MilestoneFacility;
        var first = progress.Selected;
        var iron = first.Requirements[0];
        var copper = first.Requirements[1];
        var processor = AssetDatabase.LoadAssetAtPath<BuildingDefinition>("Assets/ScriptableObjects/Buildings/BD_MetalProcessor.asset");
        var plate = AssetDatabase.LoadAssetAtPath<ProcessingRecipeDefinition>("Assets/ScriptableObjects/Recipes/PR_IronPlate.asset");
        Check(!grid.IsUnlocked(processor) && !grid.IsUnlocked(plate), "T0-2 이전 잠금");
        var buildingList = Object.FindAnyObjectByType<BuildingCatalogUI>();
        Check(!buildingList.Entries.Any(e => e.Building == processor), "미해금 금속 가공기 목록 제외");
        var manager = Object.FindAnyObjectByType<BuildingPlacementManager>();
        manager.EnterBuildMode(processor);
        Check(!manager.IsBuildMode && !grid.CanPlaceBuilding(new GridPosition(25, 25), processor.Size, processor, out _),
            "건설 모드와 직접 배치 잠금");
        var initial = Place(def, new GridPosition(15, 15));
        var station = initial.GetComponent<CentralTechnologyCenter>();
        Check(!grid.CanPlaceBuilding(new GridPosition(-20, -20), def.Size, def, out _), "중복 건설");
        Check(!station.TryApprove(first) && !station.CargoConnected, "미납 승인 / 분리 상태");
        var port = initial.GetInputPort(0).AdjacentCell;
        Check(station.TryReceive(iron.Item, 1, initial.Origin) == 0, "입력부 밖 거절");
        var belt = Place(AssetDatabase.LoadAssetAtPath<BuildingDefinition>(
            "Assets/ScriptableObjects/Buildings/BD_ConveyorBelt.asset"), port);
        var conveyor = belt.GetComponent<Conveyor>();
        conveyor.Configure(GridDirection.West, GridDirection.East);
        Check(conveyor.TryReceive(iron.Item, 1, belt.GetInputPort(0).AdjacentCell) == 1, "벨트 입력");
        float deadline = Time.realtimeSinceStartup + 5;
        while (conveyor.StoredAmount > 0 && Time.realtimeSinceStartup < deadline) await Task.Delay(20);
        Check(progress.Count(first, iron) == 1 && conveyor.StoredAmount == 0, "실제 컨베이어 납품");
        Check(station.TryReceive(iron.Item, 100, port) == 29 && !station.CanApprove, "요구 수량 상한");
        Check(station.TryReceive(iron.Item, 1, port) == 0, "화물망 없는 초과분");
        grid.ReleaseBuilding(initial.gameObject);
        Object.Destroy(initial.gameObject);
        var replacement = Place(def, new GridPosition(4, -2));
        station = replacement.GetComponent<CentralTechnologyCenter>();
        port = replacement.GetInputPort(4).AdjacentCell;
        Check(progress.Count(first, iron) == 30 && station.CargoConnected, "재건설과 화물망");
        grid.Warehouse.SetLimits(copper.Item, 0, 2);
        Check(station.TryReceive(copper.Item, 30, port) == 22 && grid.Warehouse.GetAmount(copper.Item) == 2,
            "납품 후 잉여품 상한");
        Check(station.CanApprove && !progress.IsComplete(first), "수동 승인 대기");
        details.SelectBuilding(replacement);
        await Click("Approve");
        Check(!GameObject.Find("MilestoneDelivery/Approve").GetComponent<Button>().interactable, "다음 단계 승인 비활성화");
        Check(progress.IsComplete(first) && !station.TryApprove(first) && grid.IsUnlocked(processor) &&
            grid.IsUnlocked(plate) && progress.Selected.IsTierEntry, "승인 후 해금 및 중복 승인 거절");
        Check(buildingList.Entries.Count(e => e.Building == processor) == 1 &&
            buildingList.Entries.All(e => grid.IsUnlocked(e.Building)), "승인 직후 해금한 건물만 목록에 반영");
        Check(Place(processor, new GridPosition(25, 25)).GetComponent<RecipeProcessor>().TrySelectRecipe(0, plate),
            "해금 후 제작법 선택");
        var order = new DeliveryOrder(catalog.Research[0].Levels[1].Requirements);
        Check(!order.TryApprove(), "공통 주문 조기 승인 금지");
        foreach (var q in catalog.Research[0].Levels[1].Requirements)
            Check(order.Deliver(q.Item, int.MaxValue) == q.Amount, "연구 원가");
        Check(order.TryApprove() && !order.TryApprove(), "공통 연구 승인");
        bool branch = false;
        for (int i = 0; i < catalog.Milestones.Count && progress.Selected != null; i++)
        {
            var m = progress.Selected;
            Check(m.Prerequisites.All(progress.IsComplete), "선행 조건 " + m.name);
            if (m.Requirements[0].Type == MilestoneRequirementType.Delivery)
            {
                if (progress.Available.Count > 1 && !branch)
                {
                    var q = m.Requirements[0];
                    station.TryReceive(q.Item, 1, port);
                    details.RefreshView();
                    await Click("NextGoal");
                    Check(progress.Selected != m && progress.Count(m, q) == 1, "병렬 목표 변경");
                    branch = true;
                    continue;
                }
                foreach (var q in m.Requirements)
                    station.TryReceive(q.Item, q.Amount - progress.Count(m, q), port);
                Check(station.TryApprove(m), "승인 " + m.name);
            }
            else if (m.Tier == TechnologyTier.Tier7 && !m.IsTierEntry)
            {
                // 30분짜리 마지막 제작법만 시간을 직접 진행시켜 실제 출력과 최초 생산 기록을 함께 검증한다.
                var recipe = AssetDatabase.LoadAssetAtPath<ProcessingRecipeDefinition>("Assets/ScriptableObjects/Recipes/PR_PACTER.asset");
                var platform = Place(recipe.Building, new GridPosition(-30, -30));
                var machine = platform.GetComponent<RecipeProcessor>();
                Check(machine.TrySelectRecipe(0, recipe), "최종 제작법");
                foreach (var input in recipe.Inputs)
                    Check(machine.TryReceive(input.Item, input.Amount, platform.GetInputPort(0).AdjacentCell) == input.Amount,
                        "최종 재료 " + input.Item.name);
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(BuildingState).GetMethod("Tick", flags).Invoke(platform.State, new object[] { recipe.ProcessingTime });
                Check(machine.OutputAmount == 1 && progress.IsComplete(m), "최종 생산품 유지 및 자동 완료");
            }
            else
            {
                foreach (var q in m.Requirements)
                {
                    int before = grid.Warehouse.Total;
                    progress.RecordProduction(q.Item, q.Amount);
                    Check(grid.Warehouse.Total == before, "생산 기록은 비소모");
                }
            }
            Check(progress.IsComplete(m), "완료 " + m.name);
        }
        details.RefreshView();
        Check(branch && progress.Selected == null && catalog.Milestones.All(progress.IsComplete), "전체 마일스톤 완료");
        int stock = grid.Warehouse.Total;
        Check(station.TryReceive(iron.Item, 1, port) == 1 && grid.Warehouse.Total == stock + 1, "최종 완료 후 입고");
        var menu = Object.FindAnyObjectByType<GameMenuUI>();
        menu.OpenMilestones();
        Check(menu.GetComponentInChildren<MilestoneMenuUI>().SelectedTier == TechnologyTier.Tier7, "게임 메뉴 진행도 동기화");
        menu.Close();
        return new { checks, milestones = catalog.Milestones.Count, tier = progress.Tier.ToString() };
    }
}
