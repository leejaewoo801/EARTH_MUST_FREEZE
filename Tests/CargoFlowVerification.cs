// Unity Pipeline, 새 MainScene의 임시 화물망에서 입고부터 출고까지 검사한다.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class CargoFlowVerification
{
    public static async Task<object> Run()
    {
        var grid = Object.FindFirstObjectByType<GridSystem>();
        var manager = Object.FindFirstObjectByType<BuildingPlacementManager>();
        var warehouse = manager.Warehouse;
        var details = Object.FindFirstObjectByType<BuildingDetailsUI>();
        var iron = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/ScriptableObjects/Items/ID_IronIngot.asset");
        var copper = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/ScriptableObjects/Items/ID_CopperIngot.asset");
        if (!Application.isPlaying || warehouse.Total != 0 || Object.FindAnyObjectByType<CargoPipe>() != null ||
            !grid.TryGetBuildingAt(default, out var elevator)) throw new Exception("Requires fresh MainScene");
        var fixtures = new List<GameObject>();
        int checks = 0;
        float speed = Time.timeScale;
        void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            checks++;
        }
        LogisticsBuildingDefinition Definition(string name) => AssetDatabase.LoadAssetAtPath<LogisticsBuildingDefinition>(
            "Assets/ScriptableObjects/Buildings/BD_" + name + ".asset");
        BuildingInstance Place(string name, int x, int z, int rotation = 0)
        {
            var d = Definition(name);
            var pos = new GridPosition(x,z);
            var size = d.GetRotatedSize(rotation);
            Check(grid.CanPlaceBuilding(pos, size, d, out _, rotation), "Can place " + name + pos);
            var go = Object.Instantiate(d.BuildingPrefab, grid.GetBuildingCenterWorldPosition(pos, size), Quaternion.Euler(0,90 * rotation,0));
            fixtures.Add(go);
            Check(grid.TryOccupy(pos,size,go), "Occupy " + name);
            var instance = go.GetComponent<BuildingInstance>();
            instance.Initialize(grid,d,pos,size,rotation,null);
            return instance;
        }
        void Connect()
        {
            var path = new CargoPipePath(elevator.GetComponent<BuildingInstance>(),GridDirection.East);
            path.Preview(new GridPosition(17,0));
            Check(path.Complete(Definition("LargeCargoPipe")), "Build or reconnect route");
        }
        async Task Until(Func<bool> done, string message)
        {
            float timeout = Time.realtimeSinceStartup + 4;
            while (!done() && Time.realtimeSinceStartup < timeout) await Task.Delay(12);
            Check(done(), message);
        }
        async Task Click(string name)
        {
            int frame = Time.frameCount;
            await Until(()=>Time.frameCount > frame + 1, "UI frame");
            Canvas.ForceUpdateCanvases();
            var go = GameObject.Find(name);
            Check(go != null, "Visible " + name);
            var r = (RectTransform)go.transform;
            var data = new PointerEventData(EventSystem.current) {
                position = RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data,hits);
            Check(hits.Count > 0 && hits[0].gameObject == go, "Raycast " + name);
            ExecuteEvents.Execute(go,data,ExecuteEvents.pointerClickHandler);
        }
        try
        {
            Time.timeScale = 4;
            Connect();
            var input = Place("CargoInputNode",-4,0).GetComponent<CargoNode>();
            var source = Place("ConveyorBelt",-5,0).GetComponent<Conveyor>();
            source.Configure(GridDirection.West,GridDirection.East);
            var output = Place("CargoOutputNode",22,0,2).GetComponent<CargoNode>();
            var dest = Place("ConveyorBelt",23,0).GetComponent<Conveyor>();
            dest.Configure(GridDirection.East,GridDirection.West);
            var remoteInput = Place("CargoInputNode",17,3,1).GetComponent<CargoNode>();
            var remoteBelt = Place("ConveyorBelt",17,4,1).GetComponent<Conveyor>();
            remoteBelt.Configure(GridDirection.North,GridDirection.South);
            var directOutput = Place("CargoOutputNode",-4,2).GetComponent<CargoNode>();
            var directBelt = Place("ConveyorBelt",-5,2,2).GetComponent<Conveyor>();
            directBelt.Configure(GridDirection.East,GridDirection.West);
            Check(remoteInput.ConnectedBelt == remoteBelt && directOutput.ConnectedBelt == directBelt, "Rotated input and direct output");
            Check(input.ConnectedBelt == source && output.IsConnected && output.ConnectedBelt == null, "Port orientation");
            Check(input.TryReceive(iron, 1, new GridPosition(-4,1)) == 0 && output.TryReceive(iron,1,new GridPosition(23,0)) == 0,
                "Reject wrong port and reverse flow");
            Check(source.TryReceive(iron,1,new GridPosition(-6,0)) == 1, "Load source");
            await Until(()=>warehouse.Total == 1, "Direct elevator input");
            Check(source.StoredAmount == 0 && warehouse.GetAmount(iron) == 1, "Deposit once");
            warehouse.SetLimits(iron,0,1);
            source.TryReceive(iron,1,new GridPosition(-6,0));
            await Until(()=>source.TransferProgress >= 1, "Limited belt reaches end");
            Check(source.StoredAmount == 1 && warehouse.Total == 1, "Rejected stock stays on conveyor");
            warehouse.Add(copper,warehouse.Capacity);
            warehouse.SetLimits(iron,0,int.MaxValue);
            await Task.Delay(50);
            Check(source.StoredAmount == 1 && warehouse.Total == warehouse.Capacity, "Full warehouse");
            warehouse.Remove(copper,int.MaxValue);
            await Until(()=>warehouse.Total == 2 && source.StoredAmount == 0, "Resume on available space");
            details.SelectBuilding(output.GetComponent<BuildingInstance>());
            await Click("ChooseCargo");
            await Click(iron.ID);
            Check(output.OutputItem == iron && warehouse.Total == 2, "Pick stock while wrong belt faces node");
            await Click("PauseCargo");
            dest.Configure(GridDirection.West,GridDirection.East);
            await Task.Delay(50);
            Check(output.Paused && dest.StoredAmount == 0 && warehouse.Total == 2, "Per-node pause");
            await Click("PauseCargo");
            await Until(()=>dest.TransferProgress >= 1, "Output conveyor fills");
            Check(warehouse.Total == 1 && dest.StoredAmount == 1 && dest.CurrentItem == iron, "Blocked output does not consume more");
            warehouse.SetLimits(iron,1,20000);
            var container = Place("Container",24,0).GetComponent<ItemContainer>();
            await Until(()=>container.StoredAmount == 1,"Downstream receives");
            Check(dest.StoredAmount == 0 && warehouse.Total == 1, "Respect minimum stock");
            var first = CargoPipe.At(grid,new GridPosition(8,0));
            grid.ReleaseBuilding(first.gameObject);
            first.gameObject.SetActive(false);
            fixtures.Add(first.gameObject);
            typeof(CargoPipe).GetMethod("Disconnect",BindingFlags.Instance | BindingFlags.NonPublic).Invoke(first,new object[]{grid});
            warehouse.SetLimits(iron,0,int.MaxValue);
            await Task.Delay(60);
            Check(!output.IsConnected && input.IsConnected && warehouse.Total == 1 && dest.StoredAmount == 0, "Broken pipe stops remote output");
            Check(!remoteInput.IsConnected && directOutput.IsConnected, "Independent elevator connection");
            Check(remoteBelt.TryReceive(copper,1,new GridPosition(17,5)) == 1, "Feed remote input");
            await Until(()=>remoteBelt.TransferProgress >= 1, "Broken pipe holds incoming item");
            Check(warehouse.GetAmount(copper) == 0 && remoteBelt.StoredAmount == 1, "No transfer on detached pipe");
            Connect();
            await Until(()=>container.StoredAmount == 2, "Reconnect resumes without resetting item");
            Check(output.IsConnected && warehouse.GetAmount(iron) == 0 && dest.StoredAmount == 0, "Conserve items end-to-end");
            Check(warehouse.GetAmount(copper) == 1 && remoteBelt.StoredAmount == 0, "Remote input resumes after reconnect");
            Time.timeScale = 0;
            directOutput.SelectItem(copper);
            await Task.Delay(50);
            Check(warehouse.Total == 1 && directBelt.StoredAmount == 0, "No movement during menu pause");
            Time.timeScale = 4;
            await Until(()=>directBelt.StoredAmount == 1, "Direct elevator output");
            Check(directBelt.CurrentItem == copper && warehouse.Total == 0 && output.OutputItem == iron,
                "Output nodes keep independent selections");
            await Click("ChooseCargo");
            await Click("ClearCargo");
            Check(output.OutputItem == null, "Clear selection");
            return new {passed=true,checks};
        }
        finally
        {
            details.ClearSelection();
            Time.timeScale = speed;
            warehouse.SetLimits(iron,0,int.MaxValue);
            warehouse.Remove(iron,int.MaxValue);
            warehouse.Remove(copper,int.MaxValue);
            foreach (var pipe in Object.FindObjectsByType<CargoPipe>(FindObjectsSortMode.None)) fixtures.Add(pipe.gameObject);
            foreach (var go in fixtures)
            {
                grid.ReleaseBuilding(go);
                go.SetActive(false);
                Object.Destroy(go);
            }
        }
    }
}
