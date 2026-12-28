// Unity Pipeline 플레이 모드에서 각 티어와 연구 단계의 실제 표시 이미지를 검사한다.
using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MenuIconVerification
{
    public static async Task<object> Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode required");
        var menu = Object.FindAnyObjectByType<GameMenuUI>();
        var catalog = AssetDatabase.LoadAssetAtPath<ProgressionCatalog>("Assets/ScriptableObjects/ProgressionCatalog.asset");
        var frame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ArtResources/UI/IMG_EmptyItemSlot.png");
        var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/ScriptableObjects/Items" })
            .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .ToDictionary(d => d.DisplayName);
        int milestones = 0, requirements = 0, unlocks = 0, levels = 0;

        void CheckIcon(Transform slot, Sprite expected)
        {
            var icon = slot.Find("Icon")?.GetComponent<Image>();
            if (!expected || !icon || !icon.isActiveAndEnabled || icon.sprite != expected || icon.raycastTarget ||
                !icon.preserveAspect || slot.GetComponent<Image>().sprite != frame ||
                icon.rectTransform.rect.width >= ((RectTransform)slot).rect.width)
                throw new Exception("아이콘 또는 프레임 오류 " + slot.name);
        }

        try
        {
            menu.OpenMilestones();
            foreach (var tier in catalog.Milestones.Where(m => !m.IsTierEntry).GroupBy(m => m.Tier))
            {
                menu.SetUnlockedTier(tier.Key);
                foreach (var m in tier)
                {
                    GameObject.Find("Milestone" + m.SubTier).GetComponent<Button>().onClick.Invoke();
                    await Awaitable.NextFrameAsync();
                    var content = GameObject.Find("UnlockDetails").GetComponent<ScrollRect>().content;
                    for (int i = 0; i < m.Requirements.Count; i++)
                    {
                        CheckIcon(content.Find($"Requirement{i + 1}"), m.Requirements[i].Item.Icon);
                        requirements++;
                    }
                    var group = catalog.GetUnlocks(m);
                    if (group != null)
                        foreach (var name in group.Items)
                        {
                            CheckIcon(content.Find(name), items[name].Icon);
                            unlocks++;
                        }
                    foreach (var research in catalog.Research)
                        foreach (var level in research.Levels.Where(l => l.UnlockMilestone == m))
                            CheckIcon(content.Find($"{research.DisplayName} Lv.{level.Level}"), research.Icon);
                    milestones++;
                }
            }
            menu.OpenResearch();
            await Awaitable.NextFrameAsync();
            var rows = GameObject.Find("ResearchScroll").GetComponent<ScrollRect>().content;
            foreach (var research in catalog.Research)
                foreach (var level in research.Levels.Skip(1))
                {
                    CheckIcon(rows.Find($"{research.ID}/Level{level.Level}"), research.Icon);
                    levels++;
                }
            return new { passed = true, milestones, requirements, unlocks, levels };
        }
        finally
        {
            menu.Close();
            menu.SetUnlockedTier(TechnologyTier.Tier0);
        }
    }
}
