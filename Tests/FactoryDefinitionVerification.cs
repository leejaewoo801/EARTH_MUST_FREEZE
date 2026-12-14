// Unity Pipeline 편집 모드용. 임시 정의만 편집하고 원본은 읽기만 한다.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class FactoryDefinitionVerification
{
    private static int checks;
    private static readonly List<Object> copies = new();

    public static object Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드가 필요합니다.");
        checks = 0;
        try
        {
            var types = typeof(FactoryDefinition).Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(FactoryDefinition)) && !t.IsAbstract).ToArray();
            foreach (var type in types)
            {
                var definition = Keep((FactoryDefinition)ScriptableObject.CreateInstance(type));
                Check(type.GetCustomAttribute<CreateAssetMenuAttribute>()?.menuName.StartsWith("Factory/") == true, type.Name);
                definition.GetValidationError();
                using var data = new SerializedObject(definition);
                Check(data.FindProperty("m_ID") != null && data.FindProperty("craftPlanUuid") != null, "공통 메타데이터");
                Check((data.FindProperty("tier") != null) == (definition is not ResearchDefinition), "연구 계통의 중복 티어 배제");
                if (definition is UnlockableDefinition)
                    Check(data.FindProperty("category").propertyType == SerializedPropertyType.Enum &&
                        data.FindProperty("tier").enumDisplayNames[0].Contains("초기 기술"), "한글 드롭다운");
            }

            CheckRecipes();
            CheckPorts();
            CheckResearch();
            return new { passed = true, checks, definitions = types.Length };
        }
        finally
        {
            foreach (var copy in copies) Object.DestroyImmediate(copy);
            copies.Clear();
        }
    }

    private static void CheckRecipes()
    {
        var trasher = Asset<ItemDefinition>("Items/ID_Trasher");
        var ingot = Asset<ItemDefinition>("Items/ID_IronIngot");
        var item = Asset<ItemDefinition>("Items/ID_IronPlate");
        Check(trasher.ID == "ITM-0001" && trasher.Tier == TechnologyTier.Tier0 && trasher.Category == ItemCategory.RawMaterial, "기존 ID, 티어, 분류");
        var separation = Asset<ProcessingRecipeDefinition>("Recipes/PR_IronIngot");
        Check(separation.Inputs[0].Item == trasher && separation.OutputItem == ingot && separation.Inputs[0].Amount == 2 &&
            separation.OutputAmount == 1 && separation.ProcessingTime == 10 && separation.CanProcess, "기존 분리 제작법");
        Check(Asset<ProcessingBuildingDefinition>("Buildings/BD_MetalSeparatorMk1").SupportsRecipe(separation), "기존 가공 건물 참조");
        var recipe = Keep(Object.Instantiate(separation));
        Set(recipe, "inputs", Array.Empty<ItemAmount>());
        var mine = New<ProductionBuildingDefinition>();
        Set(recipe, "building", mine);
        Set(recipe, "category", RecipeCategory.Mining);
        Set(mine, "supportedRecipes", new[] { recipe });
        Check(recipe.GetValidationError() == null && !recipe.CanProcess && mine.GetValidationError() == null, "무입력 채굴");
        Check(Keep(Object.Instantiate(recipe)).Inputs.Count == 0, "이전 단일 필드 부활 방지");
        var second = New<ResourceDefinition>();
        Set(mine, "requiredResource", Asset<ResourceDefinition>("Resources/RS_Trasher"));
        Set(mine, "additionalResources", new[] { second });
        Check(mine.SupportsResource(second) && mine.SupportsResource(mine.RequiredResource) &&
            !mine.SupportsResource(New<ResourceDefinition>()), "복수 노드");

        var machine = New<ProcessingBuildingDefinition>();
        var fourth = New<ItemDefinition>();
        Set(recipe, "inputs", new[] { new ItemAmount(trasher, 1), new ItemAmount(ingot, 2), new ItemAmount(item, 3), new ItemAmount(fourth, 4) });
        Set(recipe, "outputs", new[] { new ItemAmount(ingot, 7), new ItemAmount(item, 8) });
        Set(recipe, "category", RecipeCategory.IntegratedFabrication);
        Set(recipe, "building", machine);
        Check(recipe.GetValidationError() != null && mine.GetValidationError() != null, "양방향 불일치 감지");
        Set(machine, "supportedRecipes", new[] { recipe });
        Set(machine, "recipe", recipe);
        Check(recipe.GetValidationError() == null && machine.GetValidationError() == null, "가공 설비의 기본 제작법");
        var copy = Keep(Object.Instantiate(recipe));
        Check(copy.Inputs.Count == 4 && copy.Inputs[3].Amount == 4 && copy.Outputs.Count == 2 &&
            copy.Outputs[1].Item == item && copy.Outputs[0].Amount == 7 && !copy.CanProcess, "복합 제작법 직렬화");
        Set(copy, "inputs", new[] { new ItemAmount(trasher, 1) });
        Check(!copy.CanProcess && copy.OutputItem == null, "복수 출력 차단");
        Set(copy, "processingTime", 0f);
        Check(copy.GetValidationError()?.Contains("시간") == true, "제작 시간 검증");
        Set(fourth, "m_ID", "BLD-0001");
        Check(fourth.GetValidationError() != null, "ID 접두사");
        Set(fourth, "m_ID", "ITM-9999");
        Set(fourth, "raw", true);
        Set(fourth, "defaultRecipe", recipe);
        Check(fourth.GetValidationError() != null, "기본 제작법의 생산품 검사");
        Set(recipe, "outputs", new[] { new ItemAmount(fourth, 10) });
        Check(fourth.GetValidationError() == null, "raw와 기본 제작법 공존");
    }

    private static void CheckPorts()
    {
        var logistics = New<LogisticsBuildingDefinition>();
        foreach (var (type, inputs, outputs) in new[] {
            (LogisticsType.Conveyor, 1, 1), (LogisticsType.CargoElevator, 0, 0), (LogisticsType.CargoPipe, 0, 0),
            (LogisticsType.CargoInput, 1, 0), (LogisticsType.CargoOutput, 0, 1) })
        {
            Set(logistics, "logisticsType", type);
            Check(logistics.InputPorts.Count == inputs && logistics.OutputPorts.Count == outputs &&
                logistics.TryValidatePorts(out _), type.ToString());
        }
        Set(logistics, "logisticsType", LogisticsType.Merger);
        Check(!logistics.TryValidatePorts(out _), "병합기 포트 부족");
        Set(logistics, "inputPorts", new[] { new BuildingPort(0,0,GridDirection.West),
            new BuildingPort(0,0,GridDirection.North), new BuildingPort(0,0,GridDirection.South) });
        Check(logistics.TryValidatePorts(out _), "병합기");
        Set(logistics, "logisticsType", LogisticsType.General);
        Set(logistics, "inputPorts", Array.Empty<BuildingPort>());
        Set(logistics, "outputPorts", Array.Empty<BuildingPort>());
        Check(logistics.TryValidatePorts(out _), "양쪽 빈 배열");
        var storage = Keep(Object.Instantiate(Asset<StorageBuildingDefinition>("Buildings/BD_Container")));
        Check(storage.Capacity == 10 && storage.Kind == BuildingKind.Logistics && storage.AddedInventoryCapacity == 0 &&
            storage.TryValidatePorts(out _), "기존 독립 저장고");
        Set(storage, "storageType", StorageType.InventoryExpansion);
        Set(storage, "addedInventoryCapacity", 40000);
        Check(storage.RequiresCargoNetwork && storage.AddedInventoryCapacity == 40000 && storage.Capacity == 0 &&
            storage.InputPorts.Count + storage.OutputPorts.Count == 0 && storage.GetValidationError() == null, "통합 확장 시설");
        var facility = New<InfrastructureBuildingDefinition>();
        Set(facility, "infrastructureType", InfrastructureType.EnvironmentalStabilizer);
        Check(facility.OutputPorts.Count == 0 && facility.TryValidatePorts(out _), "입력 전용 기반 시설");
        Set(facility, "consumedItem", New<ItemDefinition>());
        var levels = new List<StabilizationLevelData> { new() };
        for (int i = 1; i <= 6; i++)
        {
            var level = new StabilizationLevelData();
            Set(level, "level", i);
            Set(level, "strength", (float)i);
            Set(level, "range", Vector2Int.one * (19 + 2 * i));
            Set(level, "consumption", 4 + i);
            levels.Add(level);
        }
        Set(facility, "stabilizationLevels", levels);
        Check(Keep(Object.Instantiate(facility)).GetValidationError() == null, "안정화 단계 직렬화");
    }

    private static void CheckResearch()
    {
        var a = New<MilestoneDefinition>();
        var b = New<MilestoneDefinition>();
        Set(a, "tier", TechnologyTier.Tier2);
        Set(a, "subTier", 1);
        Set(b, "tier", TechnologyTier.Tier2);
        Set(b, "subTier", 5);
        Set(b, "prerequisites", new[] { a });
        Set(a, "prerequisites", new[] { a });
        Check(a.GetValidationError() != null, "자기 참조");
        Set(a, "prerequisites", new[] { b });
        Check(FactoryDefinitionValidation.HasCycle(a, new(), new()), "마일스톤 순환");
        Set(a, "prerequisites", Array.Empty<MilestoneDefinition>());
        Check(!FactoryDefinitionValidation.HasCycle(b, new(), new()), "정상 선행 조건");
        var item = New<ItemDefinition>();
        var conditions = new List<MilestoneRequirement>();
        foreach (MilestoneRequirementType type in Enum.GetValues(typeof(MilestoneRequirementType)))
        {
            var condition = new MilestoneRequirement();
            Set(condition, "type", type);
            Set(condition, "item", item);
            Set(condition, "amount", 10);
            conditions.Add(condition);
        }
        Set(b, "requirements", conditions.ToArray());
        var requirements = Keep(Object.Instantiate(b)).Requirements;
        Check(requirements[0].Type == MilestoneRequirementType.Delivery &&
            requirements[1].Type == MilestoneRequirementType.CumulativeProduction && requirements[1].Amount == 10 &&
            requirements[2].Type == MilestoneRequirementType.FirstProduction && requirements[2].Amount == 1, "납품과 비소모 조건");
        Set(item, "tier", TechnologyTier.Tier2);
        Set(item, "unlockMilestone", a);
        var lab = New<ResearchBuildingDefinition>();
        Check(lab.OutputPorts.Count == 0 && lab.TryValidatePorts(out _), "입력 전용 연구 건물");
        var research = New<ResearchDefinition>();
        Set(lab, "supportedResearch", new[] { research });
        Set(research, "researchBuilding", lab);
        var level = new ResearchLevelData();
        Set(level, "tier", TechnologyTier.Tier2);
        Set(level, "unlockMilestone", b);
        Set(level, "requirements", new[] { new ItemAmount(item, 200) });
        Set(level, "effects", new[] { new ResearchEffectData(ResearchEffectType.ProductionSpeed, 1.5f),
            new ResearchEffectData(ResearchEffectType.ProductionYield, 1.25f) });
        Set(research, "levels", new[] { new ResearchLevelData(), level });
        Check(research.GetValidationError() != null, "레벨 중복");
        Set(level, "level", 1);
        Check(research.GetValidationError() == null && lab.GetValidationError() == null, "연구 계통과 건물");
        var copy = Keep(Object.Instantiate(research)).Levels[1];
        Check(copy.Effects.Count == 2 && copy.Effects[1].Value == 1.25f && copy.Requirements[0].Amount == 200, "복수 연구 효과");
        Check(item.UnlockMilestone.SubTier == 1 && copy.UnlockMilestone.SubTier == 5 && item.Tier == copy.Tier, "동일 티어 내 서로 다른 해금 시점");
        Check(!new ResearchEffectData(ResearchEffectType.TransportCapacity, 0.5f).IsValid &&
            new ResearchEffectData(ResearchEffectType.StabilizationLevel, 0).IsValid &&
            !new ResearchEffectData(ResearchEffectType.ProductionYield, float.NaN).IsValid, "효과 단위 검증");
    }

    private static T Asset<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>("Assets/ScriptableObjects/" + path + ".asset");
    private static T New<T>() where T : ScriptableObject => Keep(ScriptableObject.CreateInstance<T>());
    private static T Keep<T>(T obj) where T : Object { copies.Add(obj); return obj; }
    private static void Set(object obj, string name, object value)
    {
        for (Type t = obj.GetType(); t != null; t = t.BaseType)
        {
            var field = t.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null) { field.SetValue(obj, value); return; }
        }
        throw new MissingFieldException(name);
    }
    private static void Check(bool condition, string label)
    {
        checks++;
        if (!condition) throw new Exception($"검사 {checks} 실패 {label}");
    }
}
