using Luma.AvatarCustomization;
using Luma.Interaction;
using Luma.Progression;
using Luma.Taskboard;
using UnityEngine;

namespace Luma.Testing
{
    /// Explicit registry keeps reset scoped to game saves, including data from other scenes.
    public sealed class RuntimeDataReset : ScriptableObject
    {
        public QuestCatalog[] questCatalogs;
        public TutorialEntry[] tutorials;

        public bool ResetAll()
        {
            if (questCatalogs == null || tutorials == null) return false;

            foreach (var catalog in questCatalogs) QuestTracker.ResetSavedProgress(catalog);
            foreach (var tracker in FindObjectsByType<QuestTracker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                QuestTracker.ResetSavedProgress(tracker.catalog);
                tracker.ResetRuntimeProgress();
            }
            PlayerInventory.Clear();
            Shop.ResetOwned();
            PlayerProgress.ResetAll();
            TutorialProgress.ResetAll(tutorials);
            PlayerPrefs.DeleteKey(AvatarCustomizationService.SaveKey);

            foreach (var avatar in FindObjectsByType<AvatarAppearance>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                avatar.ReloadSavedState();
            foreach (var controller in FindObjectsByType<AvatarCustomizationController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                controller.RefreshAfterReset();

            PlayerPrefs.Save();
            return true;
        }
    }
}
