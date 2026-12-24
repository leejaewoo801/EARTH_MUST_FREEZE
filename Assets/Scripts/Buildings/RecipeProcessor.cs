using System;
using System.Collections.Generic;
using UnityEngine;

// 출력별로 진행 시간을 관리하고 같은 종류의 원재료만 공유한다.
[RequireComponent(typeof(BuildingInstance))]
public sealed class RecipeProcessor : ItemReceiver
{
    private sealed class Slot
    {
        public ProcessingRecipeDefinition recipe;
        public ItemBuffer[] inputs = Array.Empty<ItemBuffer>();
        public ItemBuffer output;
        public float elapsed;
        // 제작법을 바꿔도 이미 생산한 물건은 같은 슬롯에서 다시 선택할 때까지 보존한다.
        public readonly Dictionary<ItemDefinition, ItemBuffer> products = new();
    }

    private BuildingInstance building;
    private Slot[] slots = Array.Empty<Slot>();
    private readonly Dictionary<ItemDefinition, ItemBuffer> materials = new();
    private readonly Dictionary<ItemBuffer, int> reserved = new();

    public ProcessingBuildingDefinition Definition { get; private set; }
    public int SlotCount => slots.Length;
    // 단일 출력용 상세 카드에서는 가동 중인 첫 출력, 없으면 첫 지정 출력을 보여 준다.
    public int ActiveSlot { get; private set; } = -1;
    public ProcessingRecipeDefinition Recipe => ActiveSlot >= 0 ? slots[ActiveSlot].recipe : null;
    public IReadOnlyList<ItemBuffer> Inputs => ActiveSlot >= 0 ? slots[ActiveSlot].inputs : Array.Empty<ItemBuffer>();
    public int OutputAmount => ActiveSlot >= 0 ? slots[ActiveSlot].output.Amount : 0;
    public int OutputCapacity => Recipe != null ? Recipe.OutputItem.MaxStack : 0;
    public float ProcessingRate => Recipe != null ? Recipe.OutputAmount / Recipe.ProcessingTime : 0f;
    public float ProcessingProgress => ActiveSlot >= 0 ? GetProgress(ActiveSlot) : 0f;
    public float GetProgress(int index)
    {
        Slot slot = slots[index];
        return slot.recipe != null ? Mathf.Clamp01(slot.elapsed / slot.recipe.ProcessingTime) : 0f;
    }
    public ProcessingRecipeDefinition GetRecipe(int index) => slots[index].recipe;
    public ItemBuffer GetOutput(int index) => slots[index].output;
    public int GetStoredOutput(int index, ItemDefinition item) =>
        slots[index].products.TryGetValue(item, out var buffer) ? buffer.Amount : 0;
    public int GetStoredInput(ItemDefinition item) => materials.TryGetValue(item, out var buffer) ? buffer.Amount : 0;

    internal void InitializeRecipe(BuildingInstance instance, ProcessingBuildingDefinition definition)
    {
        building = instance;
        Definition = definition;
        materials.Clear();
        reserved.Clear();
        slots = new Slot[definition.RecipePerOutput ? instance.OutputPortCount : 1];
        for (int i = 0; i < slots.Length; i++) slots[i] = new Slot();
        // 추천 제작법은 자동으로 지정하지 않는다. 미선택 상태에서는 입고와 출고가 모두 정지한다.
        ActiveSlot = -1;
    }

    // 선택 상태와 보관량은 인스턴스에만 둔다. 같은 재료는 여러 슬롯이 한 스택을 공유한다.
    public bool TrySelectRecipe(int index, ProcessingRecipeDefinition recipe)
    {
        if (index < 0 || index >= slots.Length) return false;
        if (recipe != null && (!recipe.CanProcess || !Definition.SupportsRecipe(recipe) ||
            !building.GridSystem.IsUnlocked(recipe))) return false;
        Slot slot = slots[index];
        if (slot.recipe == recipe) return true;
        if (slot.elapsed > 0f) ReleaseInputs(slot, consume: false);
        slot.recipe = recipe;
        slot.inputs = recipe == null ? Array.Empty<ItemBuffer>() : new ItemBuffer[recipe.Inputs.Count];
        slot.output = null;
        if (recipe != null)
        {
            for (int i = 0; i < recipe.Inputs.Count; i++)
            {
                var item = recipe.Inputs[i].Item;
                if (!materials.TryGetValue(item, out var buffer))
                {
                    materials[item] = buffer = new ItemBuffer();
                    reserved[buffer] = 0;
                }
                slot.inputs[i] = buffer;
            }
            if (!slot.products.TryGetValue(recipe.OutputItem, out slot.output))
                slot.products[recipe.OutputItem] = slot.output = new ItemBuffer();
        }

        RefreshActiveSlot();
        return true;
    }

    public override int TryReceive(ItemDefinition item, int amount, GridPosition sourceCell)
    {
        if (ActiveSlot < 0 || !isActiveAndEnabled || building == null || item == null ||
            amount <= 0 || !building.AcceptsFrom(sourceCell)) return 0;

        foreach (var slot in slots)
        {
            if (slot.recipe == null) continue;
            for (int i = 0; i < slot.inputs.Length; i++)
                if (slot.recipe.Inputs[i].Item == item) return slot.inputs[i].Add(item, amount);
        }
        return 0;
    }

    private void RefreshActiveSlot()
    {
        ActiveSlot = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].recipe == null) continue;
            if (ActiveSlot < 0) ActiveSlot = i;
            if (slots[i].elapsed > 0f)
            {
                ActiveSlot = i;
                break;
            }
        }
    }

    // 작업 중인 재료도 입력 스택에 포함한다. 취소 시에는 예약만 풀면 된다.
    private bool TryReserveInputs(Slot slot)
    {
        for (int i = 0; i < slot.inputs.Length; i++)
        {
            ItemBuffer buffer = slot.inputs[i];
            if (buffer.Amount - reserved[buffer] < slot.recipe.Inputs[i].Amount) return false;
        }
        for (int i = 0; i < slot.inputs.Length; i++)
            reserved[slot.inputs[i]] += slot.recipe.Inputs[i].Amount;
        return true;
    }

    private void ReleaseInputs(Slot slot, bool consume)
    {
        for (int i = 0; i < slot.inputs.Length; i++)
        {
            int amount = slot.recipe.Inputs[i].Amount;
            reserved[slot.inputs[i]] -= amount;
            if (consume) slot.inputs[i].Remove(amount);
        }
        slot.elapsed = 0f;
    }

    private void Update()
    {
        if (building == null || ActiveSlot < 0) return;
        // 같은 프레임의 신규 요청은 출력 번호순으로 처리한다. 기존 예약은 유지한다.
        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i];
            if (slot.recipe == null) continue;
            if (building.HasOutput && !slot.output.IsEmpty)
                building.TryPushOne(slot.output, outputIndex: Definition.RecipePerOutput ? i : -1);
            Advance(slot, Time.deltaTime);
        }
        RefreshActiveSlot();
    }

    private void Advance(Slot slot, float remaining)
    {
        var recipe = slot.recipe;
        while (remaining > 0f && slot.output.CanAdd(recipe.OutputItem, recipe.OutputAmount))
        {
            if (slot.elapsed == 0f && !TryReserveInputs(slot)) return;
            float needed = recipe.ProcessingTime - slot.elapsed;
            if (remaining < needed)
            {
                slot.elapsed += remaining;
                return;
            }
            remaining -= needed;
            ReleaseInputs(slot, consume: true);
            int produced = slot.output.Add(recipe.OutputItem, recipe.OutputAmount);
            building.GridSystem.Progress?.RecordProduction(recipe.OutputItem, produced);
        }
    }
}
