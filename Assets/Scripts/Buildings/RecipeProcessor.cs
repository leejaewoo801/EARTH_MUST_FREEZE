using System;
using System.Collections.Generic;
using UnityEngine;

// 한 기계는 하나의 시계로 작동한다. 출력별 제작법을 쓰는 경우에도 동시 생산하지 않는다.
[RequireComponent(typeof(BuildingInstance))]
public sealed class RecipeProcessor : ItemReceiver
{
    private sealed class Slot
    {
        public ProcessingRecipeDefinition recipe;
        public ItemBuffer[] inputs = Array.Empty<ItemBuffer>();
        public ItemBuffer output;
        // 제작법을 바꿔도 이미 생산한 물건은 같은 슬롯에서 다시 선택할 때까지 보존한다.
        public readonly Dictionary<ItemDefinition, ItemBuffer> products = new();
    }

    private BuildingInstance building;
    private Slot[] slots = Array.Empty<Slot>();
    private readonly Dictionary<ItemDefinition, ItemBuffer> materials = new();
    private int current = -1;
    private float elapsed;

    public ProcessingBuildingDefinition Definition { get; private set; }
    public int SlotCount => slots.Length;
    public int ActiveSlot => current;
    public ProcessingRecipeDefinition Recipe => current >= 0 ? slots[current].recipe : null;
    public IReadOnlyList<ItemBuffer> Inputs => current >= 0 ? slots[current].inputs : Array.Empty<ItemBuffer>();
    public int OutputAmount => current >= 0 ? slots[current].output.Amount : 0;
    public int OutputCapacity => Recipe != null ? Recipe.OutputItem.MaxStack : 0;
    public float ProcessingRate => Recipe != null ? Recipe.OutputAmount / Recipe.ProcessingTime : 0f;
    public float ProcessingProgress => Recipe != null ? Mathf.Clamp01(elapsed / Recipe.ProcessingTime) : 0f;
    public ProcessingRecipeDefinition GetRecipe(int index) => slots[index].recipe;
    public ItemBuffer GetOutput(int index) => slots[index].output;
    public int GetStoredOutput(int index, ItemDefinition item) =>
        slots[index].products.TryGetValue(item, out var buffer) ? buffer.Amount : 0;
    public int GetStoredInput(ItemDefinition item) => materials.TryGetValue(item, out var buffer) ? buffer.Amount : 0;

    internal void InitializeRecipe(BuildingInstance instance, ProcessingBuildingDefinition definition)
    {
        building = instance;
        Definition = definition;
        slots = new Slot[definition.RecipePerOutput ? instance.OutputPortCount : 1];
        for (int i = 0; i < slots.Length; i++) slots[i] = new Slot();
        // 추천 제작법은 자동으로 지정하지 않는다. 미선택 상태에서는 입고와 출고가 모두 정지한다.
        current = -1;
    }

    // 선택 상태와 보관량은 인스턴스에만 둔다. 같은 재료는 여러 슬롯이 한 스택을 공유한다.
    public bool TrySelectRecipe(int index, ProcessingRecipeDefinition recipe)
    {
        if (index < 0 || index >= slots.Length) return false;
        if (recipe != null && (!recipe.CanProcess || !Definition.SupportsRecipe(recipe))) return false;
        Slot slot = slots[index];
        if (slot.recipe == recipe) return true;
        slot.recipe = recipe;
        slot.inputs = recipe == null ? Array.Empty<ItemBuffer>() : new ItemBuffer[recipe.Inputs.Count];
        slot.output = null;
        if (recipe != null)
        {
            for (int i = 0; i < recipe.Inputs.Count; i++)
            {
                var item = recipe.Inputs[i].Item;
                if (!materials.TryGetValue(item, out var buffer)) materials[item] = buffer = new ItemBuffer();
                slot.inputs[i] = buffer;
            }
            if (!slot.products.TryGetValue(recipe.OutputItem, out slot.output))
                slot.products[recipe.OutputItem] = slot.output = new ItemBuffer();
        }

        // 현재 작업을 바꾼 경우에만 경과 시간을 초기화한다. 재료는 완료 시점에만 소모된다.
        if (current == index || current < 0)
        {
            elapsed = 0f;
            current = NextSlot(index);
        }
        return true;
    }

    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (current < 0 || !isActiveAndEnabled || building == null || item == null ||
            amount <= 0 || !building.AcceptsFrom(sourceCell)) return 0;

        foreach (var slot in slots)
        {
            if (slot.recipe == null) continue;
            for (int i = 0; i < slot.inputs.Length; i++)
                if (slot.recipe.Inputs[i].Item == item) return slot.inputs[i].Add(item, amount);
        }
        return 0;
    }

    // 출력이 가득 찬 칸은 건너뛴다. 전부 막히면 첫 지정 칸에서 출고를 기다린다.
    private int NextSlot(int first)
    {
        int fallback = -1;
        for (int offset = 0; offset < slots.Length; offset++)
        {
            int index = (first + offset) % slots.Length;
            Slot slot = slots[index];
            if (slot.recipe == null) continue;
            if (fallback < 0) fallback = index;
            if (slot.output.CanAdd(slot.recipe.OutputItem, slot.recipe.OutputAmount)) return index;
        }
        return fallback;
    }

    private void Update()
    {
        if (building == null || current < 0) return;
        for (int i = 0; i < slots.Length; i++)
        {
            var output = slots[i].output;
            if (output != null && !output.IsEmpty)
                building.TryPushOne(output, outputIndex: Definition.RecipePerOutput ? i : -1);
        }
        // 느린 공급에서도 재료가 더 많이 드는 제작법이 계속 밀리지 않도록 순서를 유지한다.
        current = NextSlot(current);
        float remaining = Time.deltaTime;
        while (current >= 0)
        {
            Slot slot = slots[current];
            var recipe = slot.recipe;
            if (!slot.output.CanAdd(recipe.OutputItem, recipe.OutputAmount)) return;
            for (int i = 0; i < slot.inputs.Length; i++)
                if (slot.inputs[i].Amount < recipe.Inputs[i].Amount) return;

            if (elapsed + remaining < recipe.ProcessingTime)
            {
                elapsed += remaining;
                return;
            }
            remaining -= recipe.ProcessingTime - elapsed;
            elapsed = 0f;
            for (int i = 0; i < slot.inputs.Length; i++) slot.inputs[i].Remove(recipe.Inputs[i].Amount);
            slot.output.Add(recipe.OutputItem, recipe.OutputAmount);
            current = NextSlot(current + 1);
        }
    }
}
