// Unity Pipeline, 새 MainScene 플레이 모드에서 실행한다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class WarehouseVerification
{
    public static async Task<object> Run()
    {
        const string key = "Warehouse.SortOrder";
        var menu = Object.FindFirstObjectByType<GameMenuUI>();
        var inventory = Object.FindFirstObjectByType<BuildingPlacementManager>().Warehouse;
        var grid = Object.FindFirstObjectByType<GridSystem>();
        if (!Application.isPlaying || inventory.Total != 0 || menu.IsOpen || Object.FindAnyObjectByType<CargoPipe>() != null)
            throw new InvalidOperationException("Use a fresh MainScene");
        var all = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/ScriptableObjects/Items" })
            .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        var items = new List<ItemAmount>();
        var fixtures = new List<GameObject>();
        int checks = 0, previous = PlayerPrefs.GetInt(key, -1);
        void Check(bool ok, string what)
        {
            if (!ok) throw new Exception(what);
            checks++;
        }
        async Task Frame()
        {
            int start = Time.frameCount;
            while (Time.frameCount < start + 2) await Task.Delay(12);
            Canvas.ForceUpdateCanvases();
        }
        async Task Click(string name)
        {
            await Frame();
            var go = GameObject.Find(name);
            Check(go != null, name);
            var rect = (RectTransform)go.transform;
            var pointer = new PointerEventData(EventSystem.current) {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && hits[0].gameObject == go, "Raycast " + name);
            ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerClickHandler);
        }
        LogisticsBuildingDefinition Building(string name) => AssetDatabase.LoadAssetAtPath<LogisticsBuildingDefinition>(
            "Assets/ScriptableObjects/Buildings/BD_" + name + ".asset");
        GameObject Place(string name, int x, int z)
        {
            var definition = Building(name);
            var cell = new GridPosition(x,z);
            var go = Object.Instantiate(definition.BuildingPrefab, grid.GetBuildingCenterWorldPosition(cell, definition.Size), Quaternion.identity);
            fixtures.Add(go);
            Check(grid.TryOccupy(cell, definition.Size, go), "Free test site " + name);
            go.GetComponent<BuildingInstance>().Initialize(grid, definition, cell, definition.Size, 0, null);
            return go;
        }
        try
        {
            var a = all[0];
            var b = all[1];
            var model = new WarehouseInventory();
            model.SetCapacity(int.MaxValue);
            Check(model.Add(a, int.MaxValue) == int.MaxValue && model.TypeCount == 1 && model.Add(b, 1) == 0, "One entry per type");
            Check(model.Remove(a, int.MaxValue) == int.MaxValue && model.TypeCount == 0, "Zero removes entry");
            Check(!model.SetLimits(a, 4, 3) && model.SetLimits(a, 10, 100), "Validate item limits");
            Check(model.Add(a, 500) == 100 && model.Remove(a, 500) == 90, "Respect minimum and maximum");
            Check(model.SetLimits(a, 0, 3) && model.GetAmount(a) == 10 && model.Add(a, 1) == 0, "Lowering limit keeps stock");
            Check(model.Add(null, 1) == 0 && model.Add(a,-1) == 0 && model.Remove(b,1) == 0, "Invalid requests");

            Check(inventory.Capacity == 20000 && grid.TryGetBuildingAt(default, out _), "Region capacity");
            var storage = Place("StorageFacility", 4, 0);
            var mega = Place("MegaStorageFacility", 7, 0);
            Place("Container", -1, 4);
            await Frame();
            Check(inventory.Capacity == 70000 && inventory.Total == 0, "Connected warehouses only, no item transfer");
            Check(inventory.Add(a, 50000) == 50000 && inventory.Add(a, 60000) == 20000 && inventory.TypeCount == 1, "Partial deposit");
            grid.ReleaseBuilding(storage);
            await Frame();
            Check(inventory.Capacity == 20000 && inventory.Total == 70000 && inventory.Add(b, 1) == 0, "Keep over-capacity inventory");
            inventory.Remove(a, int.MaxValue);
            grid.ReleaseBuilding(mega);
            grid.TryGetBuildingAt(default, out var elevator);
            var path = new CargoPipePath(elevator.GetComponent<BuildingInstance>(), GridDirection.East);
            path.Preview(new GridPosition(17,0));
            Check(path.Complete(Building("LargeCargoPipe")), "Temporary pipe");
            var first = CargoPipe.At(grid, new GridPosition(8,0));
            var last = CargoPipe.At(grid, new GridPosition(17,0));
            fixtures.Add(first.gameObject);
            fixtures.Add(last.gameObject);
            Place("StorageFacility", 16, 3);
            await Frame();
            Check(inventory.Capacity == 30000 && inventory.Total == 0, "Reachable pipe adds capacity only");
            grid.ReleaseBuilding(first.gameObject);
            await Frame();
            Check(inventory.Capacity == 20000, "Disconnected pipe");

            PlayerPrefs.DeleteKey(key);
            menu.OpenGame();
            await Click("WarehouseTab");
            var page = menu.GetComponentInChildren<WarehouseMenuUI>();
            var scroll = page.GetComponentInChildren<ScrollRect>();
            var fill = (RectTransform)page.transform.Find("CapacityBar/Fill");
            TMP_Text Label(string name) => page.transform.Find(name).GetComponent<TMP_Text>();
            await Frame();
            Check(Label("Capacity").text == $"0 / {20000:N0}" && fill.rect.width == 0 &&
                scroll.content.GetComponentsInChildren<WarehouseItemUI>().Length == 0, "Empty warehouse");
            Check(Label("WarehouseSort/SortLabel").text == "이름 (오름차순)", "Default sorting");
            for (int i = 0; i < all.Length; i++) inventory.Add(all[i], 1 + (17 * i) % 79);
            inventory.CopyTo(items);
            await Frame();
            Check(Mathf.Abs(fill.anchorMax.x - (float)inventory.Total / inventory.Capacity) < .0001f && fill.anchorMin.x == 0, "Usage bar");
            var names = StringComparer.Create(CultureInfo.GetCultureInfo("ko-KR"), false);
            foreach (int sort in new[] { 0, 1, 2, 3 })
            {
                if (sort > 0)
                {
                    await Click("WarehouseSort");
                    Check(page.SortOpen, "Sort opens");
                    await Click("SortOption" + sort);
                    await Frame();
                }
                Check(!page.SortOpen && PlayerPrefs.GetInt(key,0) == sort, "Sort selection");
                var ordered = (sort switch
                {
                    0 => items.OrderBy(x => x.Item.ItemName, names),
                    1 => items.OrderByDescending(x => x.Item.ItemName, names),
                    2 => items.OrderBy(x => x.Amount).ThenBy(x => x.Item.ItemName, names),
                    _ => items.OrderByDescending(x => x.Amount).ThenBy(x => x.Item.ItemName, names)
                }).ToArray();
                Check(scroll.content.GetComponentsInChildren<WarehouseItemUI>().Length == all.Length, "Slot count");
                for (int i = 0; i < ordered.Length; i++)
                {
                    var slot = (RectTransform)scroll.content.GetChild(i);
                    var title = slot.Find("ItemName").GetComponent<TMP_Text>();
                    var amount = slot.Find("Quantity").GetComponent<TMP_Text>();
                    Check(title.text == ordered[i].Item.ItemName && amount.text == ordered[i].Amount.ToString(), "Sort order " + i);
                    Check(!title.isTextTruncated && !title.isTextOverflowing && title.textInfo.lineCount == 1 &&
                        title.renderedWidth <= slot.rect.width + .5f, "Fit name " + title.text);
                    Check(slot.Find("Frame/Icon").GetComponent<Image>().sprite == ordered[i].Item.Icon, "Icon");
                }
            }
            Check(scroll.content.GetChild(8).position.y == scroll.content.GetChild(0).position.y &&
                scroll.content.GetChild(9).position.y < scroll.content.GetChild(0).position.y, "Nine columns");
            var left = (RectTransform)scroll.content.GetChild(0);
            var right = (RectTransform)scroll.content.GetChild(8);
            Check(scroll.viewport.InverseTransformPoint(left.TransformPoint(left.rect.min)).x >= scroll.viewport.rect.xMin &&
                scroll.viewport.InverseTransformPoint(right.TransformPoint(right.rect.max)).x <= scroll.viewport.rect.xMax,
                "All nine columns must fit inside the viewport");
            scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down * 4 });
            Check(scroll.verticalScrollbar.gameObject.activeInHierarchy && scroll.content.anchoredPosition.y > 0, "Scroll list");
            menu.Close();
            menu.OpenWarehouse();
            await Frame();
            Check(Label("WarehouseSort/SortLabel").text == "수량 (내림차순)", "Keep sort when reopened");
            foreach (var item in all) inventory.Remove(item, int.MaxValue);
            inventory.Add(a, 20000);
            await Frame();
            Check(scroll.content.GetComponentsInChildren<WarehouseItemUI>().Length == 1 && fill.anchorMax.x == 1 &&
                Label("Percent").text == "100 %", "Refresh and reuse slots");
            return new { passed = true, checks, types = items.Count };
        }
        finally
        {
            menu.Close();
            if (previous == -1) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetInt(key,previous);
            foreach (var item in all) inventory.Remove(item, int.MaxValue);
            foreach (var go in fixtures)
            {
                grid.ReleaseBuilding(go);
                go.SetActive(false);
                Object.Destroy(go);
            }
        }
    }
}
