using Luma.Interaction;
using UnityEngine;

namespace Luma.Progression
{
    /// Put on the taskboard model: tapping it opens the taskboard screen.
    /// Uses the TaskboardUI in the scene, or spawns one from the prefab the first time.
    public class TaskboardInteractable : Interactable
    {
        [Tooltip("Spawned once if the scene has no TaskboardUI yet.")]
        public TaskboardUI uiPrefab;

        public override void Interact()
        {
            var ui = TaskboardUI.Instance;
            if (ui == null && uiPrefab != null) ui = Instantiate(uiPrefab);
            if (ui != null) ui.Open();
            else Debug.LogWarning("[Taskboard] No TaskboardUI to open.", this);
        }
    }
}
