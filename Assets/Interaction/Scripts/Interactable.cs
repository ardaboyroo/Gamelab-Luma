using UnityEngine;

namespace Luma.Interaction
{
    /// Base for anything in the world the player can tap to interact with (an apple, a chest, ...).
    /// Needs a Collider on this object or a child so the tap can hit it.
    /// The InteractionTapper in the scene finds the tapped Interactable and calls Interact().
    public abstract class Interactable : MonoBehaviour
    {
        [Tooltip("How close the player must be (world units) for a tap to work. 0 = from anywhere.")]
        [Min(0f)] public float interactRange = 25f;

        /// Extra rule on top of the range check, e.g. "already picked up".
        public virtual bool CanInteract => isActiveAndEnabled;

        public abstract void Interact();

        protected virtual void OnEnable() => InteractionTapper.Ensure();

        /// True when the local player is close enough (or when there is no player to check).
        public bool InRange()
        {
            if (interactRange <= 0f) return true;
            var player = PlayerService.Instance != null ? PlayerService.Instance.LocalPlayer : null;
            if (player == null) return true;

            Vector3 p = player.transform.position;
            Vector3 closest = transform.position;
            foreach (var c in GetComponentsInChildren<Collider>())
                if (c.enabled) { closest = c.ClosestPoint(p); break; }

            Vector3 flat = closest - p;
            flat.y = 0f;   // ignore height, the player is tall
            return flat.magnitude <= interactRange;
        }
    }
}
