using System.Collections;
using UnityEngine;

namespace Luma.Interaction
{
    /// An item lying in the world (e.g. an apple). Walk over it (or tap it) to pick it up: it shrinks away,
    /// goes into the PlayerInventory and a "1x appel opgepakt" message pops up.
    public class ItemPickup : Interactable
    {
        [Tooltip("Same id = same item (counts are added together).")]
        public string itemId = "apple";
        [Tooltip("Name shown in the message.")]
        public string displayName = "appel";
        [Min(1)] public int amount = 1;

        [Tooltip("Pick it up by walking over it (needs a trigger collider).")]
        public bool pickUpOnTouch = true;
        [Tooltip("Pick it up by tapping it.")]
        public bool pickUpOnTap = false;

        [Header("Disappear")]
        [Min(0f)] public float shrinkTime = 0.2f;
        [Tooltip("Off: the object is only switched off, so it could be brought back (respawn) later.")]
        public bool destroyAfterPickup = true;

        bool _taken;

        public override bool CanInteract => pickUpOnTap && !_taken && isActiveAndEnabled;

        void Awake() => ItemNames.Register(itemId, displayName);

        public override void Interact() => PickUp();

        public void PickUp()
        {
            if (_taken) return;
            _taken = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            PlayerInventory.Add(itemId, amount);   // the PickupPopup listens to this
            StartCoroutine(Disappear());
        }

        IEnumerator Disappear()
        {
            Vector3 start = transform.localScale;
            for (float t = 0f; t < shrinkTime; t += Time.deltaTime)
            {
                float k = t / shrinkTime;
                transform.localScale = start * (1f - k * k);
                yield return null;
            }

            if (destroyAfterPickup) Destroy(gameObject);
            else
            {
                transform.localScale = start;
                gameObject.SetActive(false);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (!pickUpOnTouch || _taken) return;
            var player = other.GetComponentInParent<Player>();
            if (player == null) return;
            if (PlayerService.Instance != null && PlayerService.Instance.LocalPlayer != null && player != PlayerService.Instance.LocalPlayer) return;
            PickUp();
        }
    }
}
