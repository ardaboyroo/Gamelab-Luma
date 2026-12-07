using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;

/// Tap the house to go inside, the same way the menu's 'Huis' button does
/// (via the SwitchScene in the managers). A drag (walking with the joystick) doesn't count.
public class HouseEntrance : MonoBehaviour
{
    [Tooltip("The house that can be tapped. Leave empty to use this object.")]
    public Transform house;

    [Tooltip("Used when there is no SwitchScene in the scene.")]
    public string houseScene = "HouseInterior";

    [Tooltip("Only allow entering when the player is this close to the house (world units). 0 = from anywhere on screen.")]
    [Min(0f)] public float maxPlayerDistance = 0f;

    [Header("Tap")]
    [Tooltip("A touch that moves further than this (pixels) is a drag, not a tap.")]
    public float maxTapMove = 25f;
    public float maxTapTime = 0.4f;

    Collider[] _colliders;
    Renderer[] _renderers;
    bool _tracking, _entering;
    Vector2 _downPos;
    float _downTime;

    Transform House => house != null ? house : transform;

    void Awake()
    {
        _colliders = House.GetComponentsInChildren<Collider>(true);
        _renderers = House.GetComponentsInChildren<Renderer>(true);
    }

    void Update()
    {
        if (_entering || !CanEnter()) { _tracking = false; return; }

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
        if (HitsHouse(pos)) Enter();
    }

    static Player LocalPlayer =>
        PlayerService.Instance != null ? PlayerService.Instance.LocalPlayer : null;

    bool CanEnter()
    {
        // only while walking around (not during a tutorial, menu or cutscene)
        if (TutorialDialogue.Instance != null && TutorialDialogue.Instance.IsOpen) return false;
        if (Luma.QuipService.QuipMenuUI.IsAnyVisible) return false;

        var player = LocalPlayer;
        if (player == null) return true;
        var states = player.StateManager;
        if (states != null && states.CurrentState != PlayerStates.StandardState) return false;

        if (maxPlayerDistance > 0f)
        {
            bool any = false;
            float best = float.MaxValue;
            foreach (var c in _colliders)
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                float d = Vector3.Distance(c.ClosestPoint(player.transform.position), player.transform.position);
                if (d < best) { best = d; any = true; }
            }
            if (any && best > maxPlayerDistance) return false;
        }
        return true;
    }

    public void Enter()
    {
        if (_entering) return;
        _entering = true;
        WorldIntroTutorial.NotifyEnteredHouse();

        var switcher = FindFirstObjectByType<SwitchScene>();
        if (switcher != null) switcher.DoSwitchScene();
        else if (!string.IsNullOrEmpty(houseScene)) UnityEngine.SceneManagement.SceneManager.LoadScene(houseScene);
    }

    bool HitsHouse(Vector2 screen)
    {
        Camera c = Camera.main;
        if (c == null) return false;
        Ray ray = c.ScreenPointToRay(screen);

        // the nearest solid thing under the finger must be part of the house (the player and buddy don't block it)
        float best = float.MaxValue;
        Transform bestHit = null;
        foreach (var h in Physics.RaycastAll(ray, 2000f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<Player>() != null) continue;
            if (h.collider.GetComponentInParent<DogBuddyFollow>() != null) continue;
            if (h.distance < best) { best = h.distance; bestHit = h.collider.transform; }
        }
        if (bestHit != null && bestHit.IsChildOf(House)) return true;

        // the house colliders are rough boxes: also accept a tap on the house's visible shape,
        // as long as nothing solid is in front of it
        foreach (var r in _renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r.bounds.IntersectRay(ray, out float d) && (bestHit == null || d <= best + 1f)) return true;
        }
        return false;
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
