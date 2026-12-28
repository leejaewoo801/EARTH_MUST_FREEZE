using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// GameUI의 폰트와 공통 메뉴 버튼을 사용한다. 로딩 중에도 오류와 씬 목록은 확인할 수 있다.
public sealed class RegionDebugUI : MonoBehaviour
{
    [SerializeField] private WorldManager manager;
    [SerializeField] private TMP_FontAsset font;
    private TMP_Text status;
    private readonly List<(RegionState state, TMP_Text label, UnityEngine.UI.Button button)> rows = new();
    private float refresh;

    private void Start()
    {
        var panel = MenuElements.Box(transform, "Regions", 28, 105, 332, 128,
            new Color32(14, 25, 35, 235));
        panel.raycastTarget = true;
        panel.transform.SetAsFirstSibling();
        status = MenuElements.Label(panel.transform, font, "", 13, 6, 306, 100, 17);
        status.enableAutoSizing = true;
        status.fontSizeMin = 12;
        foreach (var state in manager.State.Regions)
        {
            int y = 108 + rows.Count * 36;
            MenuElements.Box(panel.transform, "Row", 8, y, 316, 32, new Color32(49, 70, 83, 255));
            var label = MenuElements.Choice(panel.transform, font, state.RegionId, "", 8, y, 316, 32, 17,
                () => manager.Travel(state.RegionId), true);
            rows.Add((state, label, label.GetComponentInParent<UnityEngine.UI.Button>()));
        }
        panel.rectTransform.sizeDelta = new Vector2(332, 114 + rows.Count * 36);
    }

    private void Update()
    {
        refresh -= Time.unscaledDeltaTime;
        if (refresh > 0 && !manager.IsTransitioning) return;
        refresh = 0.15f;
        var current = manager.State.Current;
        var d = current?.Definition;
        string scenes = "";
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded) scenes += (scenes.Length == 0 ? "" : " + ") + scene.name;
        }
        string info = d == null ? "지역 선택" :
            $"<b>{d.regionName}</b>   ID {d.regionId}\n위험도 {d.hazardLevel}    그리드 {d.gridSize.x} × {d.gridSize.y}";
        string phase = manager.IsTransitioning ? "이동 중" : manager.LastError ?? "이동 가능";
        status.text = $"{info}\n{scenes}\n{phase}";
        foreach (var (state, label, button) in rows)
        {
            label.text = $"{state.Definition.regionName} 이동     건물 {state.Buildings.Count}";
            label.color = state == current ? new Color32(125, 232, 244, 255) : Color.white;
            button.interactable = !manager.IsTransitioning && state != current && state.IsUnlocked;
        }
    }
}
