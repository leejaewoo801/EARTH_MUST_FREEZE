// Unity Pipeline 플레이 모드용. 기본 화물 엘리베이터만 있는 MainScene에서 생산 라인을 구성한다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BearingProductionVerification
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    public static async Task<object> Run()
    {
        var grid = Object.FindAnyObjectByType<GridSystem>();
        if (!Application.isPlaying || grid == null || !grid.TryGetBuildingAt(default, out var elevator) ||
            elevator.GetComponent<BuildingInstance>()?.Definition is not LogisticsBuildingDefinition { Type: LogisticsType.CargoElevator } ||
            BuildingInstance.ActiveInstances.Any(b => b.IsInitialized && b.gameObject != elevator))
            throw new InvalidOperationException("기본 화물 엘리베이터만 있는 MainScene의 플레이 모드에서 실행하세요.");
        var manager = Object.FindAnyObjectByType<BuildingPlacementManager>();
        var bar = Object.FindAnyObjectByType<HotbarUI>();
        var details = Object.FindAnyObjectByType<BuildingDetailsUI>();
        var placed = new List<BuildingInstance>();
        float originalScale = Time.timeScale;
        int checks = 0;

        void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new Exception(message);
        }

        BuildingInstance Place(int key, int x, int z, int rotation = 0)
        {
            bar.ClickSlot(key - 1);
            var definition = manager.SelectedBuilding;
            Check(definition != null && manager.IsBuildMode, $"퀵슬롯 {key}");
            var args = new object[] { new GridPosition(x, z), definition.GetRotatedSize(rotation), rotation, null };
            Check((bool)typeof(BuildingPlacementManager).GetMethod("TryPlaceBuilding", Private).Invoke(manager, args),
                $"{definition.name} 배치 ({x}, {z})");
            var building = (BuildingInstance)args[3];
            placed.Add(building);
            return building;
        }

        void Belt(int x, int z, int endX)
        {
            bar.ClickSlot(2);
            var path = (ConveyorPath)typeof(BuildingPlacementManager).GetField("conveyorPath", Private).GetValue(manager);
            path.Begin(new GridPosition(x,z), GridDirection.West);
            typeof(BuildingPlacementManager).GetMethod("UpdateConveyorPlacement", Private)
                .Invoke(manager, new object[] { new GridPosition(endX,z) });
            Check(manager.TryCompleteConveyor(), $"컨베이어 ({x},{z}) → ({endX},{z})");
            for (int col = x; col <= endX; col++)
            {
                Check(grid.TryGetBuildingAt(new GridPosition(col,z), out var go), "벨트 점유");
                placed.Add(go.GetComponent<BuildingInstance>());
                Check(go.GetComponent<Conveyor>().TransportRate == 1f, "분당 60개 운송");
            }
        }

        // 조립기는 전용 목록에서 선택 후 확정하고, 일반 설비는 슬롯별 추천 항목을 선택한다.
        void SelectRecipe(RecipeProcessor processor, int slot)
        {
            details.SelectBuilding(processor.GetComponent<BuildingInstance>());
            void Click(string name) => details.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Single(b => b.name == name).onClick.Invoke();
            if (AssemblyDetailsUI.Supports(processor))
            {
                Click(processor.Definition.DefaultRecipe.ID);
                Click("Confirm");
            }
            else
            {
                Click("RecipeSlot" + slot);
                Click("RecipeOption1");
            }
            Check(processor.GetRecipe(slot - 1) == processor.Definition.DefaultRecipe, "시설 정보 창 제작법 지정");
        }

        try
        {
            Check(bar.Slots.Take(6).All(s => s.Building != null && s.Building.Icon != null), "건물 퀵슬롯과 아이콘");
            var miner = Place(1,5,5).GetComponent<Miner>();
            var separator = Place(2,7,4).GetComponent<RecipeProcessor>();
            var press = Place(5,11,6).GetComponent<RecipeProcessor>();
            var assembly = Place(6,15,4).GetComponent<RecipeProcessor>();
            var container = Place(4,19,6,3).GetComponent<ItemContainer>();
            Belt(6,5,6);
            Belt(10,6,10);
            Belt(14,6,14);
            Belt(10,4,14);
            Belt(19,5,19);
            manager.ExitCurrentMode();

            Check(separator.Recipe == null && press.Recipe == null && assembly.Recipe == null, "설치 시 모든 가공 설비 정지");
            SelectRecipe(separator, 1);
            SelectRecipe(separator, 3);
            SelectRecipe(press, 1);
            SelectRecipe(assembly, 1);
            Check(miner.OutputItem.ID == "ITM-0001" && miner.MiningRate == 1f, "실제 트래셔 노드 연결");
            Check(separator.Recipe.ID == "RCP-0003" && separator.Recipe.Inputs[0].Amount == 2 &&
                separator.Recipe.ProcessingTime == 10, "주괴 분리 수량과 시간");
            Check(press.Recipe.ID == "RCP-0020" && press.Recipe.Inputs[0].Amount == 3 &&
                press.Recipe.ProcessingTime == 3, "철판 가공 수량과 시간");
            Check(assembly.Recipe.ID == "RCP-0030" && assembly.Recipe.Inputs.Count == 2 &&
                assembly.Recipe.Inputs[0].Amount == 2 && assembly.Recipe.Inputs[1].Amount == 1 &&
                assembly.Recipe.ProcessingTime == 5, "베어링 조립 수량과 시간");
            Check(container.SlotCount == 10 && container.MaxItemsPerSlot == 100 && container.StoredAmount == 0, "빈 컨테이너");
            details.SelectBuilding(assembly.GetComponent<BuildingInstance>());
            var icons = details.GetComponentInChildren<AssemblyDetailsUI>()
                .GetComponentsInChildren<AssemblyItemIcon>().Where(icon => icon.Item != null)
                .Select(icon => icon.Item.ItemName).ToArray();
            Check(icons.Contains("철 주괴") && icons.Contains("철판") && icons.Contains("베어링"), "조립기 세부 정보");

            // 시간만 가속한다. 아이템을 직접 주입하거나 제작법 수치를 바꾸지 않는다.
            Time.timeScale = 8f;
            float started = Time.time;
            bool waitedForPlate = false;
            while (container.StoredAmount < 2 && Time.time - started < 180f)
            {
                await Task.Delay(50);
                if (!Application.isPlaying) throw new Exception("플레이 모드 중단");
                if (assembly.Inputs[0].Amount >= 2 && assembly.Inputs[1].IsEmpty && container.StoredAmount == 0)
                    waitedForPlate = true;
            }
            Check(waitedForPlate, "철판이 도착하기 전 철 주괴 보존");
            Check(container.StoredAmount >= 2 && container.Slots[0].Item.ID == "ITM-0027" &&
                container.UsedSlotCount == 1, $"연속 생산 실패. 보관 {container.StoredAmount}, 조립기 입력 {assembly.Inputs[0].Amount}/{assembly.Inputs[1].Amount}");
            details.SelectBuilding(container.GetComponent<BuildingInstance>());
            Check(details.StorageSlots.Count(s => s.gameObject.activeSelf) == 10 &&
                details.StorageSlots[0].Item == assembly.Recipe.OutputItem &&
                details.StorageSlots[0].Amount == container.StoredAmount, "컨테이너 표시");
            return new { passed = true, checks, buildings = placed.Count, stored = container.StoredAmount,
                product = container.Slots[0].Item.ItemName, gameSeconds = Time.time - started };
        }
        finally
        {
            Time.timeScale = originalScale;
            manager.ExitCurrentMode();
            details.ClearSelection();
            foreach (var b in placed) if (b != null) Object.DestroyImmediate(b.gameObject);
        }
    }
}
