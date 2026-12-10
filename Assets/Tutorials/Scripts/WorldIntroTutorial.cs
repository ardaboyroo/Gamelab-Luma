using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

/// First time in the world: the buddy opens the intro tutorial by itself (no '!' to tap first).
/// After the last page, a bouncing arrow points at the house door until the player walks inside.
/// Put ONE of these in the world scene. The text lives in the TutorialEntry asset.
public class WorldIntroTutorial : MonoBehaviour
{
    [Tooltip("The intro the buddy tells when the player spawns in the world for the first time.")]
    public TutorialEntry introTutorial;

    [Tooltip("Leave empty to use the buddy in the scene. Without a buddy the dialogue opens on its own.")]
    public BuddyTutorialMarker buddy;
    [Tooltip("Leave empty to use the TutorialDialogue in the scene.")]
    public TutorialDialogue dialogue;

    [Tooltip("Seconds after spawning before the buddy starts talking.")]
    [Min(0f)] public float openDelay = 0.8f;

    [Header("Go inside")]
    [Tooltip("The door the arrow points at after the intro (the HouseEntrance trigger works too).")]
    public Transform door;
    [Tooltip("Picture inside the arrow marker. It points left, the marker turns it to point down.")]
    public Sprite arrowIcon;
    [Tooltip("Height above the door's pivot, in world units.")]
    public float arrowHeight = 9f;
    public float bounceHeight = 18f;
    public float bounceSpeed = 4f;

    [Header("Progress")]
    [Tooltip("Off: the intro shows again every time you press Play (handy while testing). On: once per device.")]
    public bool rememberBetweenSessions = false;

    /// True once the player went inside after the intro (kept for this play session).
    public static bool PointedToHouseDone { get; private set; }
    static bool pointToHouse;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        PointedToHouseDone = false;
        pointToHouse = false;
    }

    /// Called by HouseEntrance when the player walks in.
    public static void NotifyEnteredHouse()
    {
        if (pointToHouse) PointedToHouseDone = true;
        pointToHouse = false;
    }

    VisualElement _arrow;

    TutorialDialogue Dialogue => dialogue != null ? dialogue : TutorialDialogue.Instance;

    IEnumerator Start()
    {
        TutorialProgress.SaveBetweenSessions = rememberBetweenSessions;
        if (buddy == null) buddy = FindFirstObjectByType<BuddyTutorialMarker>();

        if (introTutorial == null || TutorialProgress.HasSeen(introTutorial)) yield break;

        // wait for the player to exist and the spawn to settle
        float t = 0f;
        while (t < openDelay || PlayerService.Instance == null || PlayerService.Instance.LocalPlayer == null)
        {
            t += Time.unscaledDeltaTime;
            if (t > openDelay + 5f) break;   // no PlayerService: just go
            yield return null;
        }

        // wait until nothing else is in the way (menu open, another dialogue, ...)
        while (Dialogue == null || Dialogue.IsOpen || !PlayerIsFree()) yield return null;

        if (buddy != null)
        {
            buddy.TutorialFinished += OnFinished;
            buddy.Queue(introTutorial);
            buddy.OpenNext();
            // if the buddy couldn't open it right now, its '!' stays up and the player can tap it
        }
        else
        {
            Dialogue.Show(introTutorial, () => OnFinished(introTutorial));
        }
    }

    void OnDestroy()
    {
        if (buddy != null) buddy.TutorialFinished -= OnFinished;
        _arrow?.RemoveFromHierarchy();
    }

    static bool PlayerIsFree()
    {
        if (PlayerService.Instance == null || PlayerService.Instance.LocalPlayer == null) return true;
        var states = PlayerService.Instance.LocalPlayer.StateManager;
        return states == null || states.CurrentState == PlayerStates.StandardState;
    }

    void OnFinished(TutorialEntry entry)
    {
        if (entry != introTutorial) return;
        if (buddy != null) buddy.TutorialFinished -= OnFinished;
        pointToHouse = true;
    }

    // ---------- arrow above the door ----------
    void LateUpdate()
    {
        bool show = pointToHouse && door != null && PlayerIsFree() && Dialogue != null && !Dialogue.IsOpen;
        Camera c = Camera.main;
        Vector3 world = door != null ? door.position + Vector3.up * arrowHeight : Vector3.zero;
        if (show && (c == null || c.WorldToViewportPoint(world).z <= 0f)) show = false;

        if (show) EnsureArrow();
        if (_arrow == null) return;

        _arrow.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show || _arrow.panel == null) return;

        Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(_arrow.panel, world, c);
        float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * bounceSpeed)) * bounceHeight;
        float w = _arrow.resolvedStyle.width > 0 ? _arrow.resolvedStyle.width : 120f;
        float h = _arrow.resolvedStyle.height > 0 ? _arrow.resolvedStyle.height : 120f;
        _arrow.style.left = p.x - w * 0.5f;
        _arrow.style.top = p.y - h - bounce;
    }

    void EnsureArrow()
    {
        if (_arrow != null && _arrow.panel != null) return;
        var d = Dialogue;
        if (d == null || d.MarkerLayer == null) return;

        _arrow?.RemoveFromHierarchy();
        _arrow = new VisualElement { name = "house-arrow", pickingMode = PickingMode.Ignore };
        _arrow.AddToClassList("tutorial-marker");
        _arrow.style.display = DisplayStyle.None;

        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.style.flexGrow = 1;
        icon.style.marginLeft = 18;
        icon.style.marginRight = 18;
        icon.style.marginTop = 18;
        icon.style.marginBottom = 18;
        icon.style.rotate = new Rotate(-90f);   // left-pointing icon -> points down at the door
        if (arrowIcon != null)
        {
            icon.style.backgroundImage = new StyleBackground(arrowIcon);
            icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }
        _arrow.Add(icon);
        d.MarkerLayer.Add(_arrow);
    }
}
