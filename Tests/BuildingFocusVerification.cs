// Unity Pipeline, MainScene 플레이 모드에서 모든 건물 정의의 포커스 버튼을 검사한다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BuildingFocusVerification
{
    public static async Task<object> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required");
        var ui = Object.FindAnyObjectByType<BuildingDetailsUI>();
        var rig = Object.FindAnyObjectByType<FactoryCameraController>();
        var camera = rig.GetComponentInChildren<Camera>();
        var grid = new GameObject("Focus verification").AddComponent<GridSystem>();
        var originalPosition = rig.transform.position;
        var previous = ui.SelectedBuilding;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var settings = new[] { "yaw", "pitch", "distance" }.Select(n => rig.GetType().GetField(n, flags)).ToArray();
        var original = settings.Select(f => f.GetValue(rig)).ToArray();
        var apply = rig.GetType().GetMethod("ApplyCameraTransform", flags);
        var progress = rig.GetType().GetField("focusProgress", flags);
        var panels = new HashSet<string>();
        int buildings = 0;
        try
        {
            settings[0].SetValue(rig, 47f);
            settings[1].SetValue(rig, 38f);
            settings[2].SetValue(rig, 28f);
            apply.Invoke(rig, null);
            var angle = camera.transform.rotation;
            var offset = camera.transform.localPosition;
            float fov = camera.fieldOfView;
            foreach (var guid in AssetDatabase.FindAssets("t:BuildingDefinition", new[] { "Assets/ScriptableObjects/Buildings" }))
            {
                var definition = AssetDatabase.LoadAssetAtPath<BuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                var origin = new GridPosition(4, 5);
                var size = definition.GetRotatedSize(1);
                var center = grid.GetBuildingCenterWorldPosition(origin, size);
                var go = Object.Instantiate(definition.BuildingPrefab, center, Quaternion.Euler(0, 90, 0), grid.transform);
                var building = go.GetComponent<BuildingInstance>();
                building.Initialize(grid, definition, origin, size, 1, null);
                rig.transform.position = center + new Vector3(-18, 0, 14);
                ui.SelectBuilding(building);
                // 첫 렌더링 전에는 버튼의 레이캐스트 순서가 아직 지정되지 않는다.
                await Awaitable.NextFrameAsync();
                await Awaitable.EndOfFrameAsync();
                Canvas.ForceUpdateCanvases();
                var button = ui.GetComponentsInChildren<Button>().Single(b => b.name == "Focus");
                var rect = (RectTransform)button.transform;
                var title = rect.parent.Find("Title").GetComponent<TMP_Text>();
                panels.Add(rect.parent.parent.name);
                float gap = rect.anchoredPosition.x - title.rectTransform.anchoredPosition.x - title.rectTransform.rect.width;
                if (button.GetComponent<RawImage>().texture.name != "IMG_Focus" || title.isTextTruncated ||
                    gap < 0 || gap > 12 || rect.anchoredPosition.x + rect.rect.width > ((RectTransform)rect.parent).rect.width ||
                    Mathf.Abs(title.rectTransform.rect.width - title.preferredWidth) > 1f)
                    throw new Exception("Header layout " + definition.name);
                var pointer = new PointerEventData(EventSystem.current) {
                    position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                if (hits.Count == 0 || hits[0].gameObject != button.gameObject ||
                    ExecuteEvents.GetEventHandler<IDragHandler>(button.gameObject) != null)
                    throw new Exception("Focus hit area " + definition.name + " / " +
                        string.Join(", ", hits.Select(h => h.gameObject.name)));
                var start = rig.transform.position;
                if (start == center) throw new Exception("Test camera already centered " + definition.name);
                ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                if (rig.transform.position != start) throw new Exception("Instant camera jump " + definition.name);
                float remaining = Vector3.Distance(start, center);
                float previousSpeed = float.PositiveInfinity;
                float deadline = Time.realtimeSinceStartup + 3;
                int steps = 0;
                while ((float)progress.GetValue(rig) < 1f)
                {
                    await Awaitable.NextFrameAsync();
                    await Awaitable.EndOfFrameAsync();
                    var next = Vector3.Distance(rig.transform.position, center);
                    float speed = (remaining - next) / Time.unscaledDeltaTime;
                    if (Time.realtimeSinceStartup > deadline || next > remaining + 0.0001f ||
                        speed > previousSpeed + 0.1f || camera.transform.rotation != angle ||
                        camera.transform.localPosition != offset || camera.fieldOfView != fov)
                        throw new Exception("Focus motion " + definition.name + " / " + previousSpeed + " -> " + speed);
                    previousSpeed = speed;
                    remaining = next;
                    steps++;
                }
                if (steps < 2) throw new Exception("Expected gradual focus " + definition.name + " / " + steps + " / " + Time.unscaledDeltaTime);
                var point = camera.WorldToViewportPoint(center);
                if (Vector2.Distance(point, Vector2.one * 0.5f) > 0.0001f || point.z <= 0 ||
                    camera.transform.rotation != angle || camera.transform.localPosition != offset || camera.fieldOfView != fov ||
                    ui.SelectedBuilding != building || !ui.IsOpen)
                    throw new Exception("Camera focus or selection " + definition.name);
                buildings++;
                Object.DestroyImmediate(go);
            }
            foreach (var field in typeof(BuildingDetailsUI).GetFields(flags).Where(f =>
                f.FieldType == typeof(FacilityDetailsUI) && f.Name.EndsWith("Prefab") && f.Name != "facilityPrefab"))
            {
                var prefab = (FacilityDetailsUI)field.GetValue(ui);
                if (prefab == null || !panels.Contains(prefab.name + "(Clone)"))
                    throw new Exception("Missing details panel " + field.Name);
            }
            return new { passed = true, buildings, panels = panels.ToArray() };
        }
        finally
        {
            ui.ClearSelection();
            if (previous != null) ui.SelectBuilding(previous);
            Object.DestroyImmediate(grid.gameObject);
            progress.SetValue(rig, 1f);
            rig.transform.position = originalPosition;
            for (int i = 0; i < settings.Length; i++) settings[i].SetValue(rig, original[i]);
            apply.Invoke(rig, null);
        }
    }
}
