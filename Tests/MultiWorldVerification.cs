// Unity Pipeline, 새 GameCore 플레이 세션에서 실행한다. 변경 내용은 플레이 종료 시 사라진다.
using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class MultiWorldVerification
{
    public static async Task<object> Run()
    {
        int checks = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception($"Check {checks + 1} failed: {message}");
            checks++;
        }

        var manager = Object.FindAnyObjectByType<WorldManager>();
        var placement = Object.FindAnyObjectByType<BuildingPlacementManager>();
        var camera = Object.FindAnyObjectByType<FactoryCameraController>();
        var world = manager.State;
        var home = world.Current;
        Check(Application.isPlaying && home?.RegionId == "Underground" && home.Buildings.Count == 1,
            "Start from a fresh GameCore session");
        Check(!manager.Travel(null) && !manager.Travel("unknown") && !manager.Travel(home.RegionId), "invalid/same");
        Check(world.Warehouse.Capacity == 60000 && world.Warehouse.Total == 0, "global storage");
        var grid = manager.ActiveRegion.grid;
        var beltDef = placement.Hotbar[2].building;
        var startSpeed = Time.timeScale;
        var startTime = Time.timeAsDouble;

        void Inspect(int size)
        {
            var view = manager.ActiveRegion;
            grid = view.grid;
            Physics.SyncTransforms();
            Check(SceneManager.sceneCount == 2 && SceneManager.GetSceneByName("GameCore").isLoaded &&
                SceneManager.GetActiveScene() == view.gameObject.scene, "active region and GameCore only");
            Check(Object.FindObjectsByType<WorldManager>().Length == 1 &&
                Object.FindObjectsByType<BuildingPlacementManager>().Length == 1 &&
                Object.FindObjectsByType<GridSystem>().Length == 1, "single managers");
            Check(placement.Warehouse == world.Warehouse && placement.Progress == grid.Progress &&
                world.Warehouse.Capacity == 60000, "shared warehouse and progression");
            Check(grid.Width == size && grid.Height == size &&
                !grid.IsValidGridPosition(new GridPosition(grid.MaxX + 1, grid.MinZ)), "grid bounds");
            var bounds = view.plane.GetComponent<Collider>().bounds;
            Check(bounds.min == grid.GetWorldPosition(new GridPosition(grid.MinX, grid.MinZ)) &&
                bounds.max == grid.GetWorldPosition(new GridPosition(grid.MaxX + 1, grid.MaxZ + 1)), "plane bounds");
            var p = grid.GetCellCenterWorldPosition(new GridPosition(grid.MaxX,grid.MinZ));
            Check(Physics.Raycast(p + Vector3.up * 5, Vector3.down, out var hit, 10, 1 << view.plane.gameObject.layer)
                && hit.transform == view.plane, "raycast");
            Check(BuildingInstance.ActiveInstances.Count(b=>b.IsInitialized) == world.Current.Buildings.Count,
                "one view per state");
        }

        async Task Travel(string id, int size)
        {
            var old = manager.ActiveRegion;
            string previous = old.gameObject.scene.name;
            Check(manager.Travel(id) && manager.IsTransitioning && placement.UIBlocksInput, "start transition");
            placement.EnterBuildMode(beltDef);
            Check(!placement.IsPlacementMode && !manager.Travel(id), "input and double travel blocked");
            float deadline = Time.realtimeSinceStartup + 12;
            while (manager.IsTransitioning && Time.realtimeSinceStartup < deadline) await Task.Delay(10);
            Check(!manager.IsTransitioning && world.CurrentRegionId == id && manager.LastError == null,
                id + " " + manager.LastError);
            Check(old == null && !SceneManager.GetSceneByName(previous).isLoaded, "old region destroyed");
            Inspect(size);
        }

        BuildingInstance Place(BuildingDefinition d, int x, int z, int rotation = 0)
        {
            var cell = new GridPosition(x,z);
            var size = d.GetRotatedSize(rotation);
            Check(grid.CanPlaceBuilding(cell, size, d, out var node, rotation), "place " + d.name + cell);
            var obj = Object.Instantiate(d.BuildingPrefab, grid.GetBuildingCenterWorldPosition(cell,size),
                Quaternion.Euler(0,90 * rotation,0));
            Check(grid.TryOccupy(cell,size,obj), "occupy");
            var b = obj.GetComponent<BuildingInstance>();
            b.Initialize(grid,d,cell,size,rotation,node);
            if (d == beltDef) obj.GetComponent<Conveyor>().Configure(GridDirection.West,GridDirection.East);
            return b;
        }

        T At<T>(int x,int z) where T : Component
        {
            var p = new GridPosition(x,z);
            Check(grid.TryGetBuildingAt(p, out var obj) && !grid.CanPlace(p,Vector2Int.one) &&
                world.Current.TryGetBuilding(p,out var b) && b == obj.GetComponent<BuildingInstance>().State, "occupancy " + p);
            return obj.GetComponent<T>();
        }

        try
        {
            Inspect(100);
            Time.timeScale = 0;
            camera.transform.position = new Vector3(7,0,6);
            var miner = Place(placement.Hotbar[0].building,5,5);
            var resource = miner.ResourceNode.State;
            var belt = Place(beltDef,6,5);
            var processor = Place(placement.Hotbar[1].building,7,4).GetComponent<RecipeProcessor>();
            var recipe = AssetDatabase.LoadAssetAtPath<ProcessingRecipeDefinition>("Assets/ScriptableObjects/Recipes/PR_IronIngot.asset");
            Check(processor.TrySelectRecipe(0,recipe), "select recipe");
            var ore = recipe.Inputs[0].Item;
            var pipe = new CargoPipePath(manager.ActiveRegion.elevator,GridDirection.East);
            pipe.Preview(new GridPosition(17,0));
            Check(pipe.Complete(AssetDatabase.LoadAssetAtPath<LogisticsBuildingDefinition>(
                "Assets/ScriptableObjects/Buildings/BD_LargeCargoPipe.asset")), "pipes");
            var input = Place(placement.Hotbar[6].building,-4,0).GetComponent<CargoNode>();
            var source = Place(beltDef,-5,0).GetComponent<Conveyor>();
            Check(input.IsConnected && source.TryReceive(ore,1,new GridPosition(-6,0)) == 1, "cargo loading");
            int count = home.Buildings.Count;
            placement.EnterBuildMode(beltDef);
            Check(manager.ActiveRegion.runtimeGrid.activeSelf, "grid enabled");
            await Travel("TestRegion01",200);
            Check(miner == null && belt == null && processor == null && home.Buildings.Count == count, "no retained views");
            Check(world.Warehouse.Total == 0, "paused transfer");
            var second = Place(beltDef,6,5).State;
            Time.timeScale = 4;
            startTime = Time.timeAsDouble;
            float end = Time.realtimeSinceStartup + 10;
            while (Time.timeAsDouble - startTime < 15 && Time.realtimeSinceStartup < end) await Task.Delay(12);
            Time.timeScale = 0;
            double elapsed = Time.timeAsDouble - startTime;
            Check(world.Warehouse.GetAmount(ore)==1, "offscreen cargo deposit");
            await Travel("TestRegion02",300);
            var third = Place(beltDef,6,5).State;
            Check(third != second, "independent same coordinates");
            await Travel("Underground",100);
            var restored = At<RecipeProcessor>(7,4);
            int produced = restored.OutputAmount;
            int mined = At<Miner>(5,5).StoredAmount + At<Conveyor>(6,5).StoredAmount +
                restored.GetStoredInput(ore) + produced * recipe.Inputs[0].Amount;
            Check(produced > 0 && restored.Recipe == recipe && restored.ProcessingProgress > 0, "offscreen recipe and progress");
            Check(Math.Abs(mined - elapsed) < 1.1, $"item accounting {mined} / {elapsed}");
            Check(camera.transform.position == new Vector3(7,0,6) && At<BuildingInstance>(5,5).ResourceNode.State == resource,
                "camera and resource");
            Check(At<CargoPipe>(8,0).Connections != 0 && At<CargoPipe>(17,0).Connections != 0 &&
                At<CargoNode>(-4,0).IsConnected, "restore network");
            var progress = restored.ProcessingProgress;
            await Travel("TestRegion01",200);
            Check(At<BuildingInstance>(6,5).State == second,"second identity");
            await Travel("TestRegion02",300);
            Check(At<BuildingInstance>(6,5).State == third,"third identity");
            await Travel("Underground",100);
            restored = At<RecipeProcessor>(7,4);
            Check(restored.ProcessingProgress == progress && restored.OutputAmount == produced &&
                home.Buildings.Count == count && world.Warehouse.Total == 1, "no duplicate after paused loop");
            return new {checks, elapsed, mined, produced, progress, count};
        }
        finally { Time.timeScale = startSpeed; }
    }
}
