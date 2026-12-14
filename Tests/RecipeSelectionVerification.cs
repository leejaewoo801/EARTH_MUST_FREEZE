// Unity Pipeline 플레이 모드용. 실제 프리팹과 회전된 포트, UI 클릭, 운송을 함께 검사한다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class RecipeSelectionVerification
{
    public static async Task<object> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("플레이 모드가 필요합니다.");
        var ui = Object.FindFirstObjectByType<BuildingDetailsUI>();
        var fixture = new GameObject("제작법 선택 테스트");
        fixture.transform.position = new Vector3(1500, 0, 1500);
        var grid = fixture.AddComponent<GridSystem>();
        var belt = Asset<LogisticsBuildingDefinition>("Buildings/BD_Conveyor");
        var separator = Asset<ProcessingBuildingDefinition>("Buildings/BD_MetalSeparatorMk1");
        var press = Asset<ProcessingBuildingDefinition>("Buildings/BD_MetalProcessor");
        var trasher = Asset<ItemDefinition>("Items/ID_Trasher");
        var iron = Asset<ProcessingRecipeDefinition>("Recipes/PR_IronIngot");
        var copper = Asset<ProcessingRecipeDefinition>("Recipes/PR_CopperIngot");
        var aluminum = Asset<ProcessingRecipeDefinition>("Recipes/PR_AluminumIngot");
        var events = EventSystem.current;
        float scale = Time.timeScale;
        int checks = 0;

        void Check(bool ok, string message)
        {
            checks++;
            if (!ok) throw new Exception(message);
        }

        BuildingInstance Place(BuildingDefinition def, GridPosition pos, int turn)
        {
            var size = def.GetRotatedSize(turn);
            var go = Object.Instantiate(def.BuildingPrefab, grid.GetBuildingCenterWorldPosition(pos, size),
                Quaternion.Euler(0, turn * 90, 0), fixture.transform);
            Check(grid.TryOccupy(pos, size, go), "임시 점유 " + pos);
            var b = go.GetComponent<BuildingInstance>();
            b.Initialize(grid, def, pos, size, turn, null);
            return b;
        }

        Conveyor Connect(PlacedBuildingPort port, bool incoming)
        {
            var direction = incoming ? GridDirectionUtility.Opposite(port.Direction) : port.Direction;
            var conveyor = Place(belt, port.AdjacentCell, (int)direction).GetComponent<Conveyor>();
            conveyor.Configure(GridDirectionUtility.Opposite(direction), direction);
            return conveyor;
        }

        async Task Click(string name)
        {
            // 패널 활성화 직후 한 프레임이 지나야 Canvas가 새 Graphic의 입력 영역을 등록한다.
            int frame = Time.frameCount;
            await Until(() => Time.frameCount > frame, "UI 갱신 대기");
            Canvas.ForceUpdateCanvases();
            var button = ui.GetComponentsInChildren<Button>().Single(b => b.name == name);
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button, "버튼 클릭 영역 " + name + " / " + string.Join(", ", hits.Select(h => h.gameObject.name)));
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        async Task Until(Func<bool> predicate, string message)
        {
            float limit = Time.realtimeSinceStartup + 6;
            while (!predicate() && Time.realtimeSinceStartup < limit) await Task.Delay(20);
            Check(predicate(), message);
        }

        try
        {
            var b = Place(separator, new GridPosition(5, 5), 1);
            var machine = b.GetComponent<RecipeProcessor>();
            var other = Place(separator, new GridPosition(12, 5), 0).GetComponent<RecipeProcessor>();
            var entry = Connect(b.GetInputPort(0), true);
            var exits = Enumerable.Range(0, 3).Select(i => Connect(b.GetOutputPort(i), false)).ToArray();
            var source = b.GetInputPort(0).AdjacentCell;
            Time.timeScale = 6f;
            Check(entry.TryReceive(trasher, 1, entry.GetComponent<BuildingInstance>().GetInputPort(0).AdjacentCell) == 1, "벨트에 트래셔 투입");
            await Until(() => entry.TransferProgress >= 1, "미선택 설비 앞에서 벨트 대기");
            Check(machine.Recipe == null && machine.TryReceive(trasher, 1, source) == 0 && entry.StoredAmount == 1, "선택 전 입고 금지");
            Check(!machine.TrySelectRecipe(0, press.DefaultRecipe) && !machine.TrySelectRecipe(3, iron), "잘못된 제작법과 인덱스 거부");

            ui.SelectBuilding(b);
            for (int i = 1; i <= 3; i++)
            {
                await Click("RecipeSlot" + i);
                await Click("RecipeOption" + i);
            }
            Check(machine.GetRecipe(0) == iron && machine.GetRecipe(1) == copper && machine.GetRecipe(2) == aluminum, "슬롯별 선택");
            ui.ClearSelection();
            ui.SelectBuilding(b);
            Check(machine.GetRecipe(1) == copper && other.Recipe == null && separator.DefaultRecipe == iron, "창 재개와 인스턴스 격리");
            await Until(() => entry.StoredAmount == 0, "선택 후 대기 아이템 입고");
            Check(machine.TryReceive(trasher, 7, source) == 7, "주괴 세 종류의 총 원료 8개");
            float started = Time.time;
            await Until(() => exits[0].StoredAmount == 1, "첫 출구");
            Check(exits[0].CurrentItem == iron.OutputItem && exits[1].StoredAmount + exits[2].StoredAmount == 0 &&
                machine.GetStoredInput(trasher) == 6, "첫 회 철 주괴만 생산");
            await Until(() => exits[1].StoredAmount == 1, "둘째 출구");
            Check(exits[1].CurrentItem == copper.OutputItem && exits[2].StoredAmount == 0 &&
                machine.GetStoredInput(trasher) == 4, "둘째 회 구리 주괴만 생산");
            await Until(() => exits[2].StoredAmount == 1, "셋째 출구");
            float duration = Time.time - started;
            Check(exits[2].CurrentItem == aluminum.OutputItem && machine.GetStoredInput(trasher) == 0 &&
                duration >= 28 && duration < 33, "세 회에 약 30초, 알루미늄 주괴 생산과 자원 보존");

            // 철 출구만 막힌 상태에서 남는 구리 출구로 보내지 않는다.
            Object.DestroyImmediate(exits[1].gameObject);
            exits[1] = Connect(b.GetOutputPort(1), false);
            machine.TryReceive(trasher, 2, source);
            await Until(() => machine.GetOutput(0).Amount == 1, "막힌 포트 생산품 보관");
            await Task.Delay(100);
            Check(exits[1].StoredAmount == 0 && machine.GetOutput(0).Item == iron.OutputItem, "다른 출력으로 우회 금지");
            await Click("RecipeSlot1"); await Click("Clear");
            await Click("RecipeSlot2"); await Click("Clear");
            await Click("RecipeSlot3"); await Click("Clear");
            Check(machine.Recipe == null && machine.TryReceive(trasher, 1, source) == 0, "전부 해제하면 다시 입고 정지");
            machine.TrySelectRecipe(0, copper);
            Check(machine.OutputAmount == 0, "이전 생산품 혼입 금지");
            machine.TrySelectRecipe(0, iron);
            Check(machine.OutputAmount == 1, "기존 출력 보존");

            var pressBuilding = Place(press, new GridPosition(5, 12), 0);
            var machine2 = pressBuilding.GetComponent<RecipeProcessor>();
            var port = pressBuilding.GetInputPort(0).AdjacentCell;
            ui.SelectBuilding(pressBuilding);
            Check(machine2.TryReceive(iron.OutputItem, 2, port) == 0, "가공기 미지정 입고 거부");
            await Click("RecipeSlot1"); await Click("RecipeOption1");
            Check(machine2.TryReceive(iron.OutputItem, 3, port) == 3, "철판 제작법 입력");
            await Until(() => machine2.ProcessingProgress > 0, "철판 진행");
            await Click("RecipeSlot1"); await Click("RecipeOption3");
            Check(machine2.ProcessingProgress == 0 && machine2.GetStoredInput(iron.OutputItem) == 3 &&
                machine2.TryReceive(iron.OutputItem, 1, port) == 0 && machine2.TryReceive(copper.OutputItem, 2, port) == 2,
                "제작법 변경 시 재료 보존, 진행도 초기화와 입력 필터 변경");
            return new { passed = true, checks, duration };
        }
        finally
        {
            Time.timeScale = scale;
            ui.ClearSelection();
            Object.DestroyImmediate(fixture);
        }
    }

    private static T Asset<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>("Assets/ScriptableObjects/" + path + ".asset");
}
