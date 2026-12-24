using UnityEngine;
using UnityEngine.InputSystem;
using Button = UnityEngine.UI.Button;

[DefaultExecutionOrder(-300)]
public sealed class GameMenuUI : MonoBehaviour
{
    [SerializeField] private ProgressionCatalog catalog;
    [SerializeField] private Button milestoneButton;
    [SerializeField] private Button researchButton;
    [SerializeField] private BuildingPlacementManager placement;
    [SerializeField] private BuildingCatalogUI buildingCatalog;
    [SerializeField] private BuildingDetailsUI buildingDetails;
    [SerializeField] private GameObject overlay;
    [SerializeField] private RectTransform layout;
    [SerializeField] private Button[] tabs;
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private GameObject quitDialog;
    [SerializeField] private Button saveAndQuitButton;
    [SerializeField] private Button quitWithoutSavingButton;
    [SerializeField] private MilestoneMenuUI milestones;
    [SerializeField] private ResearchMenuUI research;
    [SerializeField] private WarehouseMenuUI warehouse;
    [SerializeField] private TechnologyTier unlockedTier;
    [SerializeField, Min(0), Tooltip("현재 티어에서 해금한 마지막 번호. 0이면 티어 진입 시 자동 해금만 적용합니다.")]
    private int unlockedSubTier;

    private float previousSpeed;
    private Vector2 designSize;
    public bool IsOpen => overlay.activeSelf;

    private void Awake()
    {
        overlay.SetActive(false);
        designSize = layout.sizeDelta;
        milestoneButton.onClick.AddListener(OpenMilestones);
        researchButton.onClick.AddListener(OpenResearch);
        tabs[0].onClick.AddListener(OpenGame);
        tabs[1].onClick.AddListener(OpenMilestones);
        tabs[2].onClick.AddListener(OpenResearch);
        tabs[3].onClick.AddListener(OpenWarehouse);
        resumeButton.onClick.AddListener(Close);
        quitDialog.SetActive(false);
        quitButton.onClick.AddListener(() => quitDialog.SetActive(true));
        // 저장 기능이 연결되기 전까지는 두 선택 모두 바로 종료한다.
        saveAndQuitButton.onClick.AddListener(QuitGame);
        quitWithoutSavingButton.onClick.AddListener(QuitGame);
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit();
#endif
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (IsOpen)
        {
            if (quitDialog.activeSelf) quitDialog.SetActive(false);
            else if (warehouse.isActiveAndEnabled && warehouse.SortOpen) warehouse.CloseSort();
            else if (milestones.isActiveAndEnabled && milestones.HasDetails) milestones.HideDetails();
            else Close();
            return;
        }
        // 설치 취소, 제작법 선택, 건물 목록이 먼저 Escape를 처리한다.
        if (!placement.IsPlacementMode && !buildingCatalog.IsOpen && !buildingDetails.HasSelection) OpenGame();
    }

    // 메뉴 미리보기 전용. 실제 건설·생산 권한은 변경하지 않는다.
    private bool previewTier;
    public void SetUnlockedTier(TechnologyTier tier, int subTier = 0)
    {
        previewTier = true;
        unlockedTier = tier;
        unlockedSubTier = Mathf.Max(0, subTier);
        if (milestones.isActiveAndEnabled) milestones.Show(catalog, unlockedTier, unlockedSubTier);
    }
    public void OpenGame() => Show(0);
    public void OpenMilestones() => Show(1);
    public void OpenResearch() => Show(2);
    public void OpenWarehouse() => Show(3);

    private void Show(int page)
    {
        if (quitDialog.activeSelf) return;
        if (!IsOpen)
        {
            if (buildingCatalog.IsOpen) buildingCatalog.Close();
            buildingDetails.ClearSelection();
            placement.ExitCurrentMode();
            placement.UIBlocksInput = true;
            previousSpeed = Time.timeScale;
            Time.timeScale = 0f;
            overlay.SetActive(true);
            FitLayout();
        }
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == page);
            tabs[i].image.color = i == page ? new Color32(8, 26, 42, 255) : new Color32(23, 49, 72, 255);
        }
        if (page == 1)
        {
            var progress = previewTier ? null : placement.Progress;
            milestones.Show(catalog, progress?.Tier ?? unlockedTier, unlockedSubTier, progress);
        }
        if (page == 2) research.Show(catalog);
        if (page == 3) warehouse.Show(placement.Warehouse);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (layout != null && overlay != null && IsOpen) FitLayout();
    }

    private void FitLayout()
    {
        var size = ((RectTransform)transform).rect.size;
        if (size.x <= 0 || size.y <= 0) return;
        float scale = Mathf.Min(size.x / designSize.x, size.y / designSize.y);
        // 본문은 원래 비율로 유지하고 툴바와 모달의 앵커는 실제 화면 경계에 맞춘다.
        layout.localScale = Vector3.one * scale;
        layout.sizeDelta = size / scale;
    }

    public void Close()
    {
        if (!IsOpen) return;
        quitDialog.SetActive(false);
        overlay.SetActive(false);
        Time.timeScale = previousSpeed;
        if (placement != null) placement.UIBlocksInput = false;
    }

    private void OnDisable()
    {
        if (overlay != null) Close();
    }

    private void OnDestroy()
    {
        if (milestoneButton != null) milestoneButton.onClick.RemoveListener(OpenMilestones);
        if (researchButton != null) researchButton.onClick.RemoveListener(OpenResearch);
    }
}
