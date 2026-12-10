using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;

namespace Luma.Interaction
{
    /// Turns a quick tap on the screen into an interaction with the Interactable under the finger.
    /// A drag (walking with the joystick) is not a tap. Taps on real UI are ignored.
    /// Made automatically by the first Interactable; one per scene is enough.
    public class InteractionTapper : MonoBehaviour
    {
        [Tooltip("A touch that moves further than this (pixels) is a drag, not a tap.")]
        public float maxTapMove = 25f;
        public float maxTapTime = 0.4f;
        [Tooltip("Makes small objects easier to hit with a finger: the tap also counts within this many pixels.")]
        public float fingerRadius = 40f;

        static InteractionTapper instance;

        bool _tracking;
        Vector2 _downPos;
        float _downTime;

        public static void Ensure()
        {
            if (instance != null) return;
            instance = FindFirstObjectByType<InteractionTapper>();
            if (instance == null) instance = new GameObject("Interaction Tapper").AddComponent<InteractionTapper>();
        }

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(this); return; }
            instance = this;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            if (!PlayerIsFree()) { _tracking = false; return; }

            if (Application.isMobilePlatform)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began && !_tracking && !IsOverUI(t.position)) BeginTap(t.position);
                    else if (t.phase == TouchPhase.Ended && _tracking) EndTap(t.position);
                }
            }
            else
            {
                if (Input.GetMouseButtonDown(0) && !IsOverUI(Input.mousePosition)) BeginTap(Input.mousePosition);
                else if (Input.GetMouseButtonUp(0) && _tracking) EndTap(Input.mousePosition);
            }
        }

        void BeginTap(Vector2 pos)
        {
            _tracking = true;
            _downPos = pos;
            _downTime = Time.unscaledTime;
        }

        void EndTap(Vector2 pos)
        {
            _tracking = false;
            if (Vector2.Distance(pos, _downPos) > maxTapMove || Time.unscaledTime - _downTime > maxTapTime) return;
            TryInteractAt(pos);
        }

        /// Interacts with whatever Interactable is at this screen position. Returns true if something happened.
        public static bool TryInteractAt(Vector2 screen)
        {
            var target = FindAt(screen);
            if (target == null) return false;
            target.Interact();
            return true;
        }

        static Interactable FindAt(Vector2 screen)
        {
            Camera c = Camera.main;
            if (c == null) return null;

            // 1) straight hit under the finger
            var hit = RaycastInteractable(c.ScreenPointToRay(screen));
            if (hit != null) return hit;

            // 2) small objects: the nearest usable one whose screen position is within the finger radius
            float radius = instance != null ? instance.fingerRadius : 40f;
            Interactable best = null;
            float bestDist = radius;
            foreach (var it in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
            {
                if (!it.CanInteract || !it.InRange()) continue;
                Vector3 sp = c.WorldToScreenPoint(Center(it));
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(screen, sp);
                if (d < bestDist) { bestDist = d; best = it; }
            }
            return best;
        }

        static Interactable RaycastInteractable(Ray ray)
        {
            var hits = Physics.RaycastAll(ray, 2000f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                var it = h.collider.GetComponentInParent<Interactable>();
                if (it != null) return it.CanInteract && it.InRange() ? it : null;
                if (h.collider.isTrigger) continue;                                  // other triggers don't block
                if (h.collider.GetComponentInParent<Player>() != null) continue;     // the player doesn't block
                if (h.collider.GetComponentInParent<DogBuddyFollow>() != null) continue;
                return null;                                                         // something solid is in front
            }
            return null;
        }

        static Vector3 Center(Interactable it)
        {
            var r = it.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : it.transform.position;
        }

        static bool PlayerIsFree()
        {
            var player = PlayerService.Instance != null ? PlayerService.Instance.LocalPlayer : null;
            if (player != null && player.StateManager != null && player.StateManager.CurrentState != PlayerStates.StandardState) return false;
            if (TutorialDialogue.Instance != null && TutorialDialogue.Instance.IsOpen) return false;
            return true;
        }

        static readonly List<RaycastResult> uiHits = new();
        static readonly HashSet<VisualElement> docRoots = new();
        static readonly HashSet<IPanel> checkedPanels = new();

        // Same rule as BuddyTutorialMarker: real UI (buttons, panels) blocks the tap, empty full-screen roots don't.
        static bool IsOverUI(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es != null)
            {
                uiHits.Clear();
                es.RaycastAll(new PointerEventData(es) { position = screen }, uiHits);
                foreach (var h in uiHits)
                {
                    if (!(h.module is UnityEngine.UI.GraphicRaycaster)) continue;
                    if (h.gameObject.GetComponentInParent<FloatingJoystick>(true) != null) continue;
                    return true;
                }
            }

            docRoots.Clear();
            checkedPanels.Clear();
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (doc.isActiveAndEnabled && doc.rootVisualElement != null) docRoots.Add(doc.rootVisualElement);

            foreach (var root in docRoots)
            {
                var panel = root.panel;
                if (panel == null || !checkedPanels.Add(panel)) continue;
                Vector2 p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
                VisualElement picked = panel.Pick(p);
                if (picked == null || picked == panel.visualTree || docRoots.Contains(picked)) continue;
                return true;
            }
            return false;
        }
    }
}
