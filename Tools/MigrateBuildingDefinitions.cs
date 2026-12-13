// 1회성 Unity Pipeline 도구. 기존 BuildingDefinition이 아직 구체 클래스일 때 실행한다.
// 구버전 프로젝트에서만 사용한다. 자원 조건은 부모에, 주기와 레시피는 예전 프리팹에 남아 있어야 한다.
// 1. GridPosition에 Serializable을 추가하고 새 포트 타입 및 자식 정의를 컴파일한다.
//    이때 부모는 구체 클래스로 두고 InputPorts/OutputPorts 가상 속성만 먼저 추가한다.
//    ProductionBuildingDefinition에서 자원 조건을 중복 선언하지 않는다.
// 2. 모든 씬과 에셋을 저장한 뒤 아래 Run을 실행한다. 실패하면 백업으로 원상복구한다.
// 3. 에디터를 다시 열어 메모리에 남은 옛 참조를 갱신한다. 씬과 카탈로그의 연결을 확인한다.
// 4. 부모를 추상화하면서 자원 조건을 동일한 필드명으로 생산 정의로 옮기고 런타임 코드를 적용한다.
// unity command script run --file Tools/MigrateBuildingDefinitions.cs --entry MigrateBuildingDefinitions.Run
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class MigrateBuildingDefinitions
{
    private sealed class Conversion
    {
        public string path, guid, temporary, stagingFolder, backup, data;
        public long fileId;
        public Type type;
    }

    public static object Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || typeof(BuildingDefinition).IsAbstract)
            throw new InvalidOperationException("편집 모드의 구체 부모 클래스에서만 변환할 수 있습니다.");
        string folder = "Library/BuildingDefinitionBackup/" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var plans = new List<Conversion>();
        bool writing = false;
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:BuildingDefinition", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var original = AssetDatabase.LoadAssetAtPath<BuildingDefinition>(path);
                if (original == null) throw new InvalidOperationException(path);
                if (original.GetType() != typeof(BuildingDefinition)) continue;
                if (EditorUtility.IsDirty(original) || AssetDatabase.LoadAllAssetsAtPath(path).Length != 1 ||
                    !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(original, out string id, out long fileId) || guid != id)
                    throw new InvalidOperationException("저장 상태 또는 하위 에셋 확인 필요 " + path);

                var plan = new Conversion { path = path, guid = guid, fileId = fileId, backup = folder + "/" + path };
                plans.Add(plan);
                Directory.CreateDirectory(Path.GetDirectoryName(plan.backup));
                File.Copy(path, plan.backup);
                File.Copy(path + ".meta", plan.backup + ".meta");
                Stage(original, plan);
            }

            // 모든 사본이 준비될 때까지 실제 에셋을 변경하지 않는다. 원본 .meta에는 쓰지 않는다.
            writing = true;
            foreach (var plan in plans)
            {
                FileUtil.ReplaceFile(plan.temporary, plan.path);
                AssetDatabase.ImportAsset(plan.path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var result = AssetDatabase.LoadAssetAtPath<BuildingDefinition>(plan.path);
                if (result == null || result.GetType() != plan.type || EditorJsonUtility.ToJson(result) != plan.data ||
                    !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(result, out string guid, out long id) ||
                    guid != plan.guid || id != plan.fileId || !File.ReadAllBytes(plan.path + ".meta").SequenceEqual(File.ReadAllBytes(plan.backup + ".meta")))
                    throw new InvalidOperationException("변환 결과 불일치 " + plan.path);
            }
            return new { backup = folder, converted = plans.Select(p => p.path + " -> " + p.type.Name).ToArray() };
        }
        catch
        {
            // 변환 도중 실패하면 이번 실행에서 백업한 파일만 전부 복구한다.
            if (writing)
                foreach (var plan in plans)
                {
                    FileUtil.ReplaceFile(plan.backup, plan.path);
                    AssetDatabase.ImportAsset(plan.path, ImportAssetOptions.ForceUpdate);
                }
            throw;
        }
        finally
        {
            foreach (var plan in plans)
            {
                if (plan.temporary != null) AssetDatabase.DeleteAsset(plan.temporary);
                if (!string.IsNullOrEmpty(plan.stagingFolder) && Directory.Exists(plan.stagingFolder) &&
                    !Directory.EnumerateFileSystemEntries(plan.stagingFolder).Any())
                    AssetDatabase.DeleteAsset(plan.stagingFolder);
            }
        }
    }

    private static void Stage(BuildingDefinition original, Conversion plan)
    {
        var prefab = original.BuildingPrefab;
        if (prefab == null) throw new InvalidOperationException("프리팹 누락 " + plan.path);
        var extractor = prefab.GetComponent<Extractor>();
        var furnace = prefab.GetComponent<Smelter>();
        var storage = prefab.GetComponent<Storage>();
        var belt = prefab.GetComponent<Conveyor>();
        if (new Component[] { extractor, furnace, storage, belt }.Count(c => c != null) != 1)
            throw new InvalidOperationException("자동 분류 불가 " + plan.path);
        var source = new SerializedObject(original);
        if (extractor == null && (source.FindProperty("requiresResourceNode").boolValue ||
            source.FindProperty("requiredResource").objectReferenceValue != null))
            throw new InvalidOperationException("자원 조건을 수동 확인해야 합니다. " + plan.path);
        plan.type = extractor != null ? typeof(ProductionBuildingDefinition) :
            storage != null ? typeof(StorageBuildingDefinition) : typeof(ProcessingBuildingDefinition);
        var copy = (BuildingDefinition)ScriptableObject.CreateInstance(plan.type);
        EditorUtility.CopySerializedManagedFieldsOnly(original, copy);
        copy.name = original.name;
        var serialized = new SerializedObject(copy);
        if (extractor != null)
            serialized.FindProperty("extractionInterval").floatValue = new SerializedObject(extractor).FindProperty("extractionInterval").floatValue;
        if (furnace != null) serialized.FindProperty("recipe").objectReferenceValue = furnace.Recipe;
        if (storage != null) serialized.FindProperty("capacity").intValue = 30;
        // 이전의 서쪽 입력, 동쪽 출력 기준 칸을 회전 전 좌표에 옮긴다.
        foreach (string field in new[] { "inputPorts", "outputPorts" })
        {
            var ports = serialized.FindProperty(field);
            if (ports == null) continue;
            ports.arraySize = 1;
            var port = ports.GetArrayElementAtIndex(0);
            var cell = port.FindPropertyRelative("localCell");
            cell.FindPropertyRelative("x").intValue = field == "inputPorts" ? 0 : original.Size.x - 1;
            cell.FindPropertyRelative("z").intValue = (original.Size.y - 1) / 2;
            port.FindPropertyRelative("direction").enumValueIndex = (int)(field == "inputPorts" ? GridDirection.West : GridDirection.East);
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        // 임시 사본도 원래 파일명을 사용해야 Unity가 에셋 이름 불일치 경고를 내지 않는다.
        string folderGuid = AssetDatabase.CreateFolder("Assets", "BuildingMigration_" + Guid.NewGuid().ToString("N"));
        plan.stagingFolder = AssetDatabase.GUIDToAssetPath(folderGuid);
        if (string.IsNullOrEmpty(plan.stagingFolder)) throw new IOException("임시 폴더 생성 실패");
        plan.temporary = plan.stagingFolder + "/" + Path.GetFileName(plan.path);
        AssetDatabase.CreateAsset(copy, plan.temporary);
        copy.name = original.name;
        EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssetIfDirty(copy);
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(copy, out string _, out long id) || id != plan.fileId ||
            original.BuildingName != copy.BuildingName || original.BuildingPrefab != copy.BuildingPrefab ||
            original.PreviewPrefab != copy.PreviewPrefab || original.Size != copy.Size || original.Icon != copy.Icon ||
            source.FindProperty("requiredResource").objectReferenceValue != serialized.FindProperty("requiredResource").objectReferenceValue ||
            source.FindProperty("requiresResourceNode").boolValue != serialized.FindProperty("requiresResourceNode").boolValue)
            throw new InvalidOperationException("원본 필드 또는 파일 ID 불일치 " + plan.path);
        plan.data = EditorJsonUtility.ToJson(copy);
    }
}
