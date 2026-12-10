using Luma.Interaction;
using UnityEditor;
using UnityEngine;

namespace Luma.Progression.EditorTools
{
    /// Testing helpers in the Unity menu bar.
    public static class ProgressionMenu
    {
        [MenuItem("Luma/Reset progress (gold, XP, tasks, shop, items, tutorials)")]
        static void ResetAll()
        {
            PlayerProgress.ResetAll();
            Shop.ResetOwned();
            PlayerInventory.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:QuestCatalog"))
                QuestTracker.ResetSavedProgress(AssetDatabase.LoadAssetAtPath<Luma.Taskboard.QuestCatalog>(AssetDatabase.GUIDToAssetPath(guid)));
            var tutorials = new System.Collections.Generic.List<TutorialEntry>();
            foreach (var guid in AssetDatabase.FindAssets("t:TutorialEntry"))
                tutorials.Add(AssetDatabase.LoadAssetAtPath<TutorialEntry>(AssetDatabase.GUIDToAssetPath(guid)));
            TutorialProgress.ResetAll(tutorials);
            Debug.Log("[Progression] Gold, XP, task progress, bought shop items, picked-up items and seen tutorials are reset.");
        }

        [MenuItem("Luma/Cheats/+100 gold")]
        static void AddGold() => PlayerProgress.AddGold(100);

        [MenuItem("Luma/Cheats/+100 XP")]
        static void AddXp() => PlayerProgress.AddXp(100);
    }
}
