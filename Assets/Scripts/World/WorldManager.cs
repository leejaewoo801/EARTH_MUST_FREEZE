using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// GameCore에 한 개만 존재한다. 전환 중에도 이미 방문한 지역의 시계는 계속 흐른다.
[DefaultExecutionOrder(-400)]
public sealed class WorldManager : MonoBehaviour
{
    [SerializeField] private RegionDefinition[] regions;
    [SerializeField] private RegionDefinition startRegion;
    [SerializeField] private ProgressionCatalog progression;
    [SerializeField] private BuildingPlacementManager placement;
    [SerializeField] private FactoryCameraController cameraRig;
    [SerializeField] private BuildingDetailsUI details;
    private RegionScene active;
    private float initialZoom;
    public WorldState State { get; private set; }
    public bool IsTransitioning { get; private set; }
    public string LastError { get; private set; }
    public RegionScene ActiveRegion => active;

    private void Awake()
    {
        placement.TravelBlocked = true;
        State = new WorldState(progression, regions, placement.ElevatorDefinition.AddedInventoryCapacity);
        placement.World = State;
    }

    private void Start()
    {
        if (startRegion == null || !State.TryGetRegion(startRegion.regionId, out var first))
        {
            LastError = "시작 지역을 지정하세요.";
            return;
        }
        cameraRig.SaveCamera(first);
        initialZoom = first.Zoom;
        Travel(first.RegionId);
    }

    private void Update()
    {
        if (!IsTransitioning && active != null) active.grid.SyncCargo();
        State.Tick(Time.deltaTime);
    }

    // 요청을 수락한 시점부터 모든 동기 입력 경로를 차단한다.
    public bool Travel(string id)
    {
        if (IsTransitioning || !State.TryGetRegion(id, out var target) || target == State.Current ||
            !target.IsUnlocked) return false;
        var definition = target.Definition;
        if (!definition.ValidGrid || string.IsNullOrWhiteSpace(definition.sceneName) ||
            !Application.CanStreamedLevelBeLoaded(definition.sceneName) ||
            SceneManager.GetSceneByName(definition.sceneName).isLoaded)
        {
            LastError = "지역 설정 또는 빌드 목록을 확인하세요.";
            return false;
        }
        LastError = null;
        IsTransitioning = placement.TravelBlocked = true;
        SwitchRegion(target);
        return true;
    }

    private async void SwitchRegion(RegionState target)
    {
        var previous = State.Current;
        try
        {
            placement.ExitCurrentMode();
            if (details != null) details.ClearSelection();
            if (previous != null)
            {
                cameraRig.SaveCamera(previous);
                active.grid.SyncCargo();
                await Unload(active.gameObject.scene);
            }
            await Load(target);
        }
        catch (Exception error)
        {
            if (this == null) return;
            LastError = error.Message;
            Debug.LogWarning($"지역 이동 실패: {error.Message}", this);
            try
            {
                // 완성되지 않은 씬만 제거하고, 직전 지역이 있다면 같은 상태로 다시 로드한다.
                var failed = SceneManager.GetSceneByName(target.Definition.sceneName);
                if (failed.isLoaded && failed != gameObject.scene) await Unload(failed);
                if (previous != null && active == null) await Load(previous);
            }
            catch (Exception recovery)
            {
                LastError = recovery.Message;
                Debug.LogWarning($"지역 복구 실패: {recovery.Message}", this);
                var partial = SceneManager.GetSceneByName(previous?.Definition.sceneName ?? "");
                if (partial.isLoaded && partial != gameObject.scene && active == null) await Unload(partial);
            }
        }
        finally
        {
            if (this != null)
            {
                IsTransitioning = false;
                placement.TravelBlocked = active == null;
            }
        }
    }

    private async Awaitable Unload(Scene scene)
    {
        SceneManager.SetActiveScene(gameObject.scene);
        var operation = SceneManager.UnloadSceneAsync(scene);
        if (operation == null) throw new InvalidOperationException("지역을 닫을 수 없습니다.");
        await operation;
        destroyCancellationToken.ThrowIfCancellationRequested();
        placement.BindRegion(null);
        State.Current = null;
        active = null;
    }

    private async Awaitable Load(RegionState target)
    {
        string sceneName = target.Definition.sceneName;
        await SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        destroyCancellationToken.ThrowIfCancellationRequested();
        var scene = SceneManager.GetSceneByName(sceneName);
        if (!scene.isLoaded || !SceneManager.SetActiveScene(scene))
            throw new InvalidOperationException($"씬 활성화 실패 {sceneName}");
        // ResourceNode.Start에서 모든 셀이 등록된 후 채굴기를 연결한다.
        await Awaitable.NextFrameAsync(destroyCancellationToken);
        RegionScene view = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.TryGetComponent(out view)) break;
        if (view == null || view.definition != target.Definition)
            throw new InvalidOperationException($"RegionScene 설정 오류 {sceneName}");
        if (!target.Visited) target.Zoom = initialZoom;
        view.Populate(target, placement.ElevatorDefinition);
        cameraRig.RestoreCamera(target);
        placement.BindRegion(view);
        target.Visited = true;
        active = view;
        State.Current = target;
    }
}
