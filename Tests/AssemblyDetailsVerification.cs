// Unity Pipeline 플레이 모드에서 임시 설비로 목록 탐색과 제작 진행을 검증한다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class AssemblyDetailsVerification
{
    public static async Task<object> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required");
        var ui = Object.FindFirstObjectByType<BuildingDetailsUI>();
        var catalog = Object.FindFirstObjectByType<BuildingCatalogUI>().Catalog;
        var panel = ui.GetComponentInChildren<AssemblyDetailsUI>(true).transform;
        var picker = panel.Find("AssemblyPicker");
        var preview = picker.Find("Details/Preview");
        var popup = (RectTransform)preview.Find("ItemTooltip");
        var label = popup.GetComponentInChildren<TMP_Text>(true);
        var scroll = picker.GetComponentInChildren<ScrollRect>(true);
        var production = panel.Find("AssemblyProduction");
        var grid = new GameObject("Assembly test").AddComponent<GridSystem>();
        var definitions = catalog.Entries.Select(e => e.building).OfType<ProcessingBuildingDefinition>().ToList();
        int checks = 0, buildings = 0, recipes = 0;
        float speed = Time.timeScale;

        void Check(bool ok, string message)
        {
            checks++;
            if (!ok) throw new Exception(message);
        }

        RecipeProcessor Select(ProcessingBuildingDefinition d)
        {
            var go = Object.Instantiate(d.BuildingPrefab, new Vector3(1500, 0, 1500), Quaternion.identity, grid.transform);
            var instance = go.GetComponent<BuildingInstance>();
            instance.Initialize(grid, d, new GridPosition(4, 4), d.Size, 0, null);
            ui.SelectBuilding(instance);
            return go.GetComponent<RecipeProcessor>();
        }

        async Task WaitForRaycast()
        {
            // 새로 켠 버튼과 재료 칸은 렌더링된 다음 프레임부터 레이캐스트할 수 있다.
            int frame = Time.frameCount;
            float timeout = Time.realtimeSinceStartup + 5;
            while (Time.frameCount == frame && Time.realtimeSinceStartup < timeout) await Task.Delay(15);
            Check(Time.frameCount != frame, "Frame timeout");
            Canvas.ForceUpdateCanvases();
        }

        async Task Click(Transform target)
        {
            await WaitForRaycast();
            var rect = (RectTransform)target;
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == target.GetComponent<Button>(),
                "Raycast: " + target.name + " / " + string.Join(", ", hits.Select(h => h.gameObject.name)));
            ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        try
        {
            Time.timeScale = 1;
            var first = Select(definitions.First(d => d.ID == "BLD-0010"));
            await Task.Delay(60);
            Check(!preview.gameObject.activeSelf && ui.IsOpen, "Empty preview");
            Check(!popup.gameObject.activeSelf && popup.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget),
                "Tooltip starts hidden and ignores raycasts");
            foreach (var slot in panel.GetComponentsInChildren<AssemblyItemIcon>(true))
            {
                var background = slot.GetComponent<Image>();
                bool requirement = slot.transform.parent == preview && slot.name.StartsWith("Requirement");
                Check(background.raycastTarget == requirement && slot.TryGetComponent<AssemblyMaterialTooltip>(out _) == requirement,
                    "Only requirements show a tooltip: " + slot.name);
                Check(background.sprite != null && background.sprite.name == "IMG_EmptyItemSlot" &&
                    slot.transform.Find("ItemIcon").GetComponent<Image>().raycastTarget == false,
                    "Separate slot and icon: " + slot.name);
            }
            var drag = panel.Find("DragHeader").GetComponent<DraggableUIPanel>();
            var start = panel.position;
            var pointer = new PointerEventData(EventSystem.current) { position = start, button = PointerEventData.InputButton.Left };
            drag.OnBeginDrag(pointer);
            pointer.position += new Vector2(48, -24);
            drag.OnDrag(pointer);
            drag.OnEndDrag(pointer);
            Check(panel.position != start && !drag.IsDragging, "Movable header");
            scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down * 4 });
            Check(scroll.content.anchoredPosition.y > 0, "Scroll long recipe list");
            scroll.verticalNormalizedPosition = 1;
            var header = scroll.content.GetChild(0);
            var arrow = (RectTransform)header.Find("Arrow");
            var center = arrow.TransformPoint(arrow.rect.center);
            await Click(header);
            Canvas.ForceUpdateCanvases();
            Check(!scroll.content.GetChild(1).gameObject.activeSelf && Vector3.Distance(center, arrow.TransformPoint(arrow.rect.center)) < .01f, "Collapse in place");
            await Click(header);
            var row = scroll.content.GetChild(1);
            var recipe = first.Definition.SupportedRecipes.Single(r => r.ID == row.name);
            await Task.Delay(40);
            await Click(row);
            Check(preview.gameObject.activeSelf && first.Recipe == null, "Preview does not start production");
            var firstSlot = preview.Find("Requirement1");
            var stationary = new PointerEventData(EventSystem.current) { position = firstSlot.position };
            ExecuteEvents.Execute(firstSlot.gameObject, stationary, ExecuteEvents.pointerEnterHandler);
            var other = first.Definition.SupportedRecipes.First(r => r.Inputs[0].Item != recipe.Inputs[0].Item);
            scroll.content.Find(other.ID).GetComponent<Button>().onClick.Invoke();
            Check(popup.gameObject.activeInHierarchy && label.text == other.Inputs[0].Item.ItemName,
                "Changing recipes updates a stationary pointer's tooltip");
            row.GetComponent<Button>().onClick.Invoke();
            var confirm = preview.Find("Confirm");
            var back = production.Find("BackToRecipes");
            await Click(confirm);
            Check(first.Recipe == recipe && production.gameObject.activeSelf, "Confirm");
            var status = production.Find("Status/Background").GetComponent<Image>();
            var statusText = status.GetComponentInChildren<TMP_Text>();
            Check(statusText.text == "재료 부족" && status.color.r > status.color.g, "Missing inputs");
            var buffer = first.GetOutput(0);
            int full = recipe.OutputItem.MaxStack;
            buffer.Add(recipe.OutputItem, full);
            ui.RefreshView();
            Check(statusText.text == "출력 필요" && status.color.b > status.color.r, "Full output takes priority");
            buffer.Remove(full);
            ui.RefreshView();
            Check(statusText.text == "재료 부족", "Output freed");
            var quantity = production.Find("Input1/Quantity").GetComponent<TMP_Text>();
            Check(quantity.text == "0", "No stock before receiving materials");
            foreach (var input in recipe.Inputs)
                Check(first.TryReceive(input.Item, input.Amount * 2, ui.SelectedBuilding.GetInputPort(0).AdjacentCell) == input.Amount * 2, "Supply");
            await Task.Delay(180);
            Check(statusText.text == "진행 중..." && status.color.g > status.color.r, "Processing");
            Check(quantity.text == (recipe.Inputs[0].Amount * 2).ToString(), "Shows stock instead of recipe amount");
            var progress = first.ProcessingProgress;
            var fill = (RectTransform)production.Find("Machine/Gauge/Fill");
            Check(progress > 0 && fill.anchorMin.y == 0 && Mathf.Abs(fill.anchorMax.y - progress) < .04f, "Bottom up fill");
            await Click(back);
            var spinner = row.Find("Running");
            Check(first.Recipe == recipe && !preview.gameObject.activeSelf && spinner.gameObject.activeInHierarchy, "Back preserves production");
            var angle = spinner.localEulerAngles.z;
            await Task.Delay(160);
            Check(Mathf.DeltaAngle(angle, spinner.localEulerAngles.z) < 0 && first.ProcessingProgress > progress, "Clockwise while producing");
            await Click(scroll.content.GetChild(2));
            Check(first.Recipe == recipe, "Browsing another recipe does not reset production");
            await Click(row);
            await Click(confirm);
            Check(first.ProcessingProgress > progress, "Reopening current recipe retains progress");
            await Click(panel.Find("Close"));
            Check(!ui.IsOpen, "Close");

            foreach (var d in definitions)
            {
                var machine = Select(d);
                bool assembly = d.InputPorts.Count == 3 && d.OutputPorts.Count == 1;
                Check(panel.gameObject.activeSelf == assembly, d.ID + " detail panel");
                if (!assembly) continue;
                buildings++;
                Check(!preview.gameObject.activeSelf, "No previous selection");
                var buttons = scroll.content.GetComponentsInChildren<Button>().ToDictionary(b => b.name);
                foreach (var option in d.SupportedRecipes)
                {
                    buttons[option.ID].onClick.Invoke();
                    var count = option.Inputs.Count;
                    await WaitForRaycast();
                    Check(machine.Recipe != option && preview.Find("ItemName").GetComponent<TMP_Text>().text == option.OutputItem.ItemName, option.ID);
                    var desc = preview.Find("Description").GetComponent<TMP_Text>();
                    Check(!string.IsNullOrWhiteSpace(desc.text) && !desc.isTextTruncated && !desc.isTextOverflowing &&
                        (string.IsNullOrWhiteSpace(option.OutputItem.Description) || desc.text == option.OutputItem.Description),
                        "Product description " + option.ID);
                    Check(preview.Find("Product/ItemIcon").GetComponent<Image>().sprite == option.OutputItem.Icon &&
                        buttons[option.ID].transform.Find("Icon/ItemIcon").GetComponent<Image>().sprite == option.OutputItem.Icon,
                        "Product sprites " + option.ID);
                    Check(preview.Find("Product/Quantity").GetComponent<TMP_Text>().text == option.OutputAmount.ToString(), "Output per craft");
                    for (int i = 1; i <= 3; i++)
                    {
                        var requirement = preview.Find("Requirement" + i);
                        Check(requirement.gameObject.activeSelf == (i <= count), "Left aligned materials");
                        if (i > count) continue;
                        var material = option.Inputs[i - 1];
                        Check(!popup.gameObject.activeSelf && requirement.Find("MaterialName") == null, "No static material name");
                        var hover = new PointerEventData(EventSystem.current) {
                            position = RectTransformUtility.WorldToScreenPoint(null, requirement.position) };
                        var hits = new List<RaycastResult>();
                        EventSystem.current.RaycastAll(hover, hits);
                        Check(hits.Count > 0 && hits[0].gameObject == requirement.gameObject,
                            $"Material raycast {option.ID}/{i}: " + string.Join(", ", hits.Select(h => h.gameObject.name)));
                        ExecuteEvents.Execute(requirement.gameObject, hover, ExecuteEvents.pointerEnterHandler);
                        Canvas.ForceUpdateCanvases();
                        Check(popup.gameObject.activeInHierarchy && label.text == material.Item.ItemName &&
                            label.textInfo.lineCount == 1 && !label.isTextTruncated && !label.isTextOverflowing,
                            "Material tooltip " + material.Item.ItemName);
                        var bounds = ((RectTransform)preview).rect;
                        var area = popup.rect;
                        area.position += (Vector2)popup.localPosition;
                        Check(area.xMin >= bounds.xMin && area.xMax <= bounds.xMax &&
                            area.yMin >= bounds.yMin && area.yMax <= bounds.yMax, "Tooltip inside preview");
                        var before = popup.position;
                        hover.position += Vector2.up * 5;
                        ExecuteEvents.Execute(requirement.gameObject, hover, ExecuteEvents.pointerMoveHandler);
                        Check(popup.position.y > before.y, "Tooltip follows pointer");
                        if (i < count)
                        {
                            ExecuteEvents.Execute(requirement.gameObject, hover, ExecuteEvents.pointerExitHandler);
                            Check(!popup.gameObject.activeSelf, "Pointer exit hides tooltip");
                        }
                        Check(requirement.Find("Quantity").GetComponent<TMP_Text>().text == material.Amount.ToString(),
                            "Material amount " + option.ID);
                    }
                    confirm.GetComponent<Button>().onClick.Invoke();
                    Check(!popup.gameObject.activeSelf, "Confirm hides tooltip");
                    Check(machine.Recipe == option && production.gameObject.activeSelf, "Apply " + option.ID);
                    Canvas.ForceUpdateCanvases();
                    for (int i = 1; i <= 3; i++)
                    {
                        var rate = production.Find("InputRate" + i).GetComponent<TMP_Text>();
                        var expected = i <= count ? $"{60f * option.Inputs[i-1].Amount / option.ProcessingTime:0.##} 개/min" : "";
                        Check(rate.text == expected && !rate.isTextTruncated && !rate.isTextOverflowing, "Input rate " + option.ID);
                        var inputName = production.Find("Input" + i + "/ItemName").GetComponent<TMP_Text>();
                        Check(inputName.text == (i <= count ? option.Inputs[i-1].Item.ItemName : "") &&
                            !inputName.isTextTruncated && !inputName.isTextOverflowing && inputName.textInfo.lineCount <= 1,
                            "Input name " + option.ID);
                        Check(production.Find("Input" + i + "/Quantity").gameObject.activeSelf == (i <= count), "Hide unused quantity");
                        Check(production.Find("Input" + i + "/ItemIcon").GetComponent<Image>().enabled == (i <= count), "Hide unused icon");
                        if (i > count) Check(production.Find("Input" + i).GetComponent<Image>().color.r < .3f, "Empty slot");
                    }
                    var outputName = production.Find("Output/ItemName").GetComponent<TMP_Text>();
                    Check(outputName.text == option.OutputItem.ItemName && outputName.textInfo.lineCount == 1 &&
                        !outputName.isTextTruncated && !outputName.isTextOverflowing, "Output name " + option.ID);
                    var outputRate = production.Find("OutputRate").GetComponent<TMP_Text>();
                    Check(outputRate.text == $"{60f * option.OutputAmount / option.ProcessingTime:0.##} 개/min" &&
                        !outputRate.isTextTruncated && !outputRate.isTextOverflowing, "Output rate");
                    back.GetComponent<Button>().onClick.Invoke();
                    Check(buttons[option.ID].transform.Find("Running").gameObject.activeSelf, "Selected recipe remains marked while waiting");
                    recipes++;
                }
            }
            Check(buildings > 0 && recipes > 0, "Assembly fixtures");
            return new { passed = true, buildings, recipes, checks };
        }
        finally
        {
            ui.ClearSelection();
            Time.timeScale = speed;
            Object.DestroyImmediate(grid.gameObject);
        }
    }
}
