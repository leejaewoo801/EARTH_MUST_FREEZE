// Unity Pipeline 플레이 모드에서 실제 씬 버튼과 키보드 입력으로 검사한다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class GameMenuVerification
{
    public static async Task<object> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("플레이 모드가 필요합니다.");
        var menu = Object.FindFirstObjectByType<GameMenuUI>();
        var manager = Object.FindFirstObjectByType<BuildingPlacementManager>();
        var catalog = Object.FindFirstObjectByType<BuildingCatalogUI>();
        var milestones = menu.GetComponentInChildren<MilestoneMenuUI>(true);
        var events = EventSystem.current;
        var original = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>("MenuTest");
        int checks = 0;
        void Check(bool valid, string message)
        {
            if (!valid) throw new Exception(message);
            checks++;
        }
        async Task Frame()
        {
            int frame = Time.frameCount;
            while (Time.frameCount == frame) await Task.Delay(10);
            Canvas.ForceUpdateCanvases();
        }
        async Task KeyPress(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            await Frame();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await Frame();
        }
        PointerEventData Hit(GameObject go, GameObject expected = null)
        {
            var rect = (RectTransform)go.transform;
            var pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Check(hits.Count > 0 && hits[0].gameObject == (expected ?? go), go.name + " 클릭 영역");
            return pointer;
        }
        async Task Click(string name)
        {
            await Frame();
            var go = GameObject.Find(name);
            Check(go != null && ExecuteEvents.Execute(go, Hit(go), ExecuteEvents.pointerClickHandler), name);
        }
        try
        {
            menu.Close();
            menu.SetUnlockedTier(TechnologyTier.Tier0);
            Check(Time.timeScale == 1 && !manager.IsPlacementMode && !catalog.IsOpen, "기본 화면");
            await Click("GameSpeedButton");
            await KeyPress(Key.Escape);
            Check(menu.IsOpen && manager.UIBlocksInput && Time.timeScale == 0, "ESC 일시정지");
            var menuRect = (RectTransform)menu.transform;
            var toolbar = (RectTransform)menu.transform.Find("Overlay/Layout/Tabs");
            var originalSize = menuRect.sizeDelta;
            try
            {
                foreach (var size in new[] { new Vector2(1147, 865), new Vector2(2560, 1080), menuRect.rect.size })
                {
                    menuRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
                    menuRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
                    await Frame();
                    var left = menuRect.InverseTransformPoint(toolbar.TransformPoint(toolbar.rect.min));
                    var right = menuRect.InverseTransformPoint(toolbar.TransformPoint(toolbar.rect.max));
                    Check(Mathf.Abs(right.y - menuRect.rect.yMax) < 0.1f, "툴바 상단 고정 " + size);
                    Check(Mathf.Abs(left.x - menuRect.rect.xMin) < 0.1f &&
                        Mathf.Abs(right.x - menuRect.rect.xMax) < 0.1f, "툴바 화면 너비 " + size);
                }
            }
            finally { menuRect.sizeDelta = originalSize; }
            await KeyPress(Key.B);
            await KeyPress(Key.Digit1);
            Check(!catalog.IsOpen && !manager.IsPlacementMode, "메뉴 아래 입력 차단");
            await Click("WarehouseTab");
            Check(GameObject.Find("Warehouse") != null && menu.IsOpen && Time.timeScale == 0, "창고 탭");
            await Click("GameTab");
            foreach (string empty in new[] { "Save", "Load", "MainMenu", "StatisticsTab", "SettingsTab" })
            {
                await Click(empty);
                Check(menu.IsOpen && GameObject.Find("Resume") != null, "빈 버튼 " + empty);
            }
            await Click("Quit");
            await Frame();
            var dialog = GameObject.Find("QuitDialog");
            Check(dialog != null && dialog.GetComponentsInChildren<Button>().Length == 2 &&
                dialog.transform.Find("Panel/Prompt").GetComponent<TMP_Text>().text == "저장하시겠습니까?", "종료 확인 창");
            foreach (var text in dialog.GetComponentsInChildren<TMP_Text>())
                Check(!text.isTextOverflowing && !text.isTextTruncated, "종료 확인 문구 " + text.text);
            Hit(GameObject.Find("SaveAndQuit"));
            Hit(GameObject.Find("QuitWithoutSaving"));
            Hit(GameObject.Find("Resume"), dialog);
            Hit(GameObject.Find("ResearchTab"), dialog);
            await KeyPress(Key.Escape);
            Check(!dialog.activeSelf && menu.IsOpen && Time.timeScale == 0, "종료 확인 취소 후 일시정지 유지");
            await Click("Resume");
            Check(!menu.IsOpen && !manager.UIBlocksInput && Time.timeScale == 2, "2배속 복귀");
            await Click("GameSpeedButton");
            await Click("MilestoneButton");
            Check(milestones.SelectedTier == TechnologyTier.Tier0 && !milestones.HasDetails, "초기 해금 티어 선택");
            await Frame();
            TMP_Text Tier(int n) => GameObject.Find("Tier" + n).GetComponentInChildren<TMP_Text>();
            Check(Tier(0).fontSize > Tier(1).fontSize && Tier(1).fontSize > Tier(2).fontSize &&
                Tier(0).alpha > Tier(1).alpha && Tier(1).alpha > Tier(2).alpha, "거리별 크기와 투명도");
            await Click("Tier1");
            await Frame();
            var unknown = GameObject.Find("Subtiers").GetComponentsInChildren<TMP_Text>();
            Check(unknown.Length == 5 && unknown.All(t => t.text.EndsWith(" 미확인") &&
                t.color == new Color(1, 1, 1, 0.3f) && !t.raycastTarget &&
                t.GetComponentInParent<Button>() == null), "미해금 티어의 이름과 선택 차단");
            menu.SetUnlockedTier(TechnologyTier.Tier1, 5);
            await Click("Tier2");
            await KeyPress(Key.Escape);
            await Click("MilestoneButton");
            Check(milestones.SelectedTier == TechnologyTier.Tier1 && Tier(1).alpha == 1f,
                "마지막 하위 항목 완료 후 다른 티어를 열어 봐도 재진입 시 해금 티어 선택");
            menu.SetUnlockedTier(TechnologyTier.Tier1, 2);
            await Frame();
            TMP_Text Sub(int n) => GameObject.Find("Milestone" + n).GetComponentInChildren<TMP_Text>();
            bool Green(int n) => Sub(n).color.g > Sub(n).color.r && Sub(n).color.r > Sub(n).color.b;
            Check(Green(1) && Green(2) && Sub(3).color == Color.white && Sub(4).color == Color.white,
                "T1-2까지 연두색, 이후 흰색");
            await Click("Milestone1");
            await Frame();
            var popup = GameObject.Find("UnlockDetails").GetComponent<ScrollRect>();
            var texts = popup.GetComponentsInChildren<TMP_Text>().Select(t => t.text).ToArray();
            Check(texts.Contains("니켈 주괴") && texts.Contains("채굴 기술 센터") && texts.Contains("채굴 효율 Lv.1"), "원본 해금 목록");
            Check(popup.content.rect.height > popup.viewport.rect.height, "상세 창 스크롤");
            Check(Green(1) && Green(2) && Sub(3).color == Color.white, "선택 중에도 해금 색상 유지");
            await Click("Dismiss");
            Check(!milestones.HasDetails && menu.IsOpen, "창 바깥 클릭");
            float X(int n) => Tier(n).transform.parent.localPosition.x;
            float start = X(2);
            float end = X(1);
            await Click("Tier2");
            Check(Mathf.Approximately(X(2), start) && !milestones.HasDetails &&
                GameObject.Find("Milestone1") == null, "전환 시작, 상세 정보 차단");
            await Frame();
            Check(X(2) < start && X(2) > end && Time.timeScale == 0, "일시정지 중에도 티어 이동");
            await Task.Delay(350);
            await Frame();
            Check(Mathf.Approximately(X(2), end) && Tier(2).alpha == 1f, "티어 이동 완료");
            await Click("Tier3");
            await Click("Tier2");
            await Task.Delay(350);
            await Frame();
            Check(milestones.SelectedTier == TechnologyTier.Tier2 && Mathf.Approximately(X(2), end), "이동 중 재선택");
            await Click("Tier1");
            await Task.Delay(350);
            await Click("Milestone3");
            Check(milestones.HasDetails && Green(2) && Sub(3).color == Color.white, "현재 티어의 미완료 항목 조회");
            await KeyPress(Key.Escape);
            Check(!milestones.HasDetails && menu.IsOpen, "상세 정보만 닫기");
            await KeyPress(Key.Escape);
            Check(!menu.IsOpen && Time.timeScale == 1, "기본 속도 복귀");
            await Click("ResearchButton");
            await Frame();
            var scroll = GameObject.Find("ResearchScroll").GetComponent<ScrollRect>();
            Check(scroll.content.childCount == 7 && scroll.GetComponentsInChildren<ResearchNodeUI>().Length == 36, "연구 7계통 36단계");
            float LevelX(Transform row, int level) => ((RectTransform)row.Find("Level" + level)).anchoredPosition.x;
            var firstRow = scroll.content.GetChild(0);
            float firstX = LevelX(firstRow, 1);
            float spacing = LevelX(firstRow, 2) - firstX;
            foreach (Transform row in scroll.content)
            {
                int count = row.GetComponentsInChildren<ResearchNodeUI>().Length;
                for (int level = 1; level <= count; level++)
                    Check(Mathf.Approximately(LevelX(row, level), firstX + (level - 1) * spacing), row.name + " 연구 열 정렬");
                var line = (RectTransform)row.Find("Connector");
                Check(Mathf.Approximately(line.rect.width, (count - 1) * spacing), row.name + " 연구 연결선 길이");
            }
            var node = GameObject.Find("RSC-0002").transform.Find("Level2").gameObject;
            var pointer = Hit(node);
            ExecuteEvents.Execute(node, pointer, ExecuteEvents.pointerEnterHandler);
            var tip = GameObject.Find("ResearchInfo").GetComponentInChildren<TMP_Text>();
            Check(tip.text.Contains("생산 속도 150%") && tip.text.Contains("생산 수율 125%"), "복수 효과");
            var panel = (RectTransform)tip.transform.parent;
            var icon = (RectTransform)node.transform;
            Vector2 Corner(RectTransform rect, Vector2 point) =>
                RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(point));
            var iconTop = Corner(icon, icon.rect.max);
            var panelTop = Corner(panel, new Vector2(panel.rect.xMin, panel.rect.yMax));
            Check(panel.anchorMin == Vector2.up && panel.anchorMax == Vector2.up && panel.pivot == Vector2.up &&
                panelTop.x > iconTop.x && Mathf.Abs(panelTop.y - iconTop.y) < 1, "아이콘 바로 오른쪽, 좌상단 정렬");
            var originalPosition = icon.position;
            try
            {
                // 해상도와 무관하게 화면 우하단에 놓아 반대쪽 배치와 하단 보정을 검사한다.
                icon.position += (Vector3)(new Vector2(Screen.width, 0) - Corner(icon, new Vector2(icon.rect.xMax, icon.rect.yMin)));
                ExecuteEvents.Execute(node, pointer, ExecuteEvents.pointerEnterHandler);
                var min = Corner(panel, panel.rect.min);
                var max = Corner(panel, panel.rect.max);
                Check(max.x < Corner(icon, icon.rect.min).x && min.x >= 0 && min.y >= -0.1f &&
                    max.y <= Screen.height, "우하단 화면 이탈 시 왼쪽에 배치");
            }
            finally { icon.position = originalPosition; }
            ExecuteEvents.Execute(node, pointer, ExecuteEvents.pointerExitHandler);
            Check(!tip.gameObject.activeInHierarchy, "연구 설명 닫기");
            scroll.verticalNormalizedPosition = 0;
            await Frame();
            Hit(GameObject.Find("RSC-0007").transform.Find("Level6").gameObject);
            menu.SetUnlockedTier(TechnologyTier.Tier4);
            await Click("MilestoneTab");
            Check(milestones.SelectedTier == TechnologyTier.Tier4, "하위 번호 없이 탭으로 진입하면 최고 해금 티어 선택");
            menu.SetUnlockedTier(TechnologyTier.Tier7);
            await Click("ResearchTab");
            await Click("MilestoneTab");
            Check(milestones.SelectedTier == TechnologyTier.Tier7, "최종 티어 유지");
            await Click("GameTab");
            await Click("Resume");
            await KeyPress(Key.B);
            Check(catalog.IsOpen, "기존 건물 목록 열기");
            await KeyPress(Key.Escape);
            Check(!catalog.IsOpen && !menu.IsOpen, "목록 닫기 우선");
            await KeyPress(Key.Digit1);
            Check(manager.IsPlacementMode, "기존 설치 모드 진입");
            await KeyPress(Key.Escape);
            Check(!manager.IsPlacementMode && !menu.IsOpen, "설치 취소 우선");
            return new { passed = true, checks };
        }
        finally
        {
            menu.Close();
            menu.SetUnlockedTier(TechnologyTier.Tier0);
            if (Time.timeScale == 2) GameObject.Find("GameSpeedButton").GetComponent<Button>().onClick.Invoke();
            InputSystem.RemoveDevice(keyboard);
            if (original != null && original.added) original.MakeCurrent();
        }
    }
}
