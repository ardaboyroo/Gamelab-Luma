using UnityEngine;
using UnityEngine.UIElements;

namespace Luma.Minimap
{
    [RequireComponent(typeof(MinimapCapture))]
    [DisallowMultipleComponent]
    public sealed class MinimapController : MonoBehaviour
    {
        [SerializeField] private VisualTreeAsset layout;
        [SerializeField, Tooltip("Optional: otherwise finds the default HUD in this scene.")] private UIDocument defaultUI;
        [SerializeField, Tooltip("Optional: otherwise uses PlayerService.LocalPlayer.")] private Transform player;
        [SerializeField] private FloatingJoystick joystick;
        private MinimapCapture capture;
        private UIDocument document;
        private Button openButton;
        private Button closeButton;
        private VisualElement mapHost;
        private VisualElement mapFrame;
        private VisualElement marker;
        private Image mapImage;
        private Label status;
        private PlayerStateManager stateManager;
        private StyleEnum<DisplayStyle> previousHudDisplay;
        private Vector3 openedPlayerPosition;
        private bool hasPlayerPosition;
        public bool IsOpen { get; private set; }

        private void Start()
        {
            capture = GetComponent<MinimapCapture>();
            if (defaultUI == null)
            {
                foreach (var candidate in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                    if (candidate.gameObject.scene == gameObject.scene && candidate.rootVisualElement.Q<Button>("minimap-btn") != null)
                    { defaultUI = candidate; break; }
            }
            if (defaultUI == null || layout == null)
            {
                Debug.LogError("Minimap needs its layout and a default HUD containing minimap-btn.", this);
                enabled = false;
                return;
            }
            if (joystick == null)
                foreach (var candidate in FindObjectsByType<FloatingJoystick>(FindObjectsSortMode.None))
                    if (candidate.gameObject.scene == gameObject.scene) { joystick = candidate; break; }

            var uiObject = new GameObject("Minimap UI");
            uiObject.SetActive(false);
            uiObject.transform.SetParent(transform, false);
            document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = defaultUI.panelSettings;
            document.sortingOrder = defaultUI.sortingOrder + 10;
            document.visualTreeAsset = layout;
            uiObject.SetActive(true);
            var root = document.rootVisualElement;
            root.style.display = DisplayStyle.None;
            closeButton = root.Q<Button>("minimap-close-btn");
            mapHost = root.Q("minimap-host");
            mapFrame = root.Q("minimap-frame");
            marker = root.Q("minimap-player");
            mapImage = root.Q<Image>("minimap-image");
            status = root.Q<Label>("minimap-status");
            closeButton.clicked += Close;
            mapHost.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            openButton = defaultUI.rootVisualElement.Q<Button>("minimap-btn");
            openButton.style.display = DisplayStyle.Flex;
            openButton.clicked += Open;
            capture.Captured += OnMapCaptured;
        }

        public void Open()
        {
            if (!isActiveAndEnabled || document == null || IsOpen) return;
            var localPlayer = PlayerService.Instance != null ? PlayerService.Instance.LocalPlayer : null;
            var target = player != null ? player : localPlayer != null ? localPlayer.transform : null;
            stateManager = target != null ? target.GetComponent<PlayerStateManager>() : null;
            if (stateManager != null && stateManager.CurrentState != PlayerStates.StandardState) return;
            hasPlayerPosition = target != null;
            if (hasPlayerPosition) openedPlayerPosition = target.position;
            if (stateManager != null) stateManager.OnStateChanged += OnPlayerStateChanged;
            previousHudDisplay = defaultUI.rootVisualElement.style.display;
            defaultUI.rootVisualElement.style.display = DisplayStyle.None;
            if (joystick != null) joystick.DisableJoystick();
            IsOpen = true;
            document.rootVisualElement.style.display = DisplayStyle.Flex;
            RefreshImageAndMarker();
            closeButton.Focus();
        }

        public void Close() => Hide(true);

        private void Hide(bool restoreHud)
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (!ReferenceEquals(stateManager, null)) stateManager.OnStateChanged -= OnPlayerStateChanged;
            bool canRestore = stateManager == null || stateManager.CurrentState == PlayerStates.StandardState;
            stateManager = null;
            if (document != null) document.rootVisualElement.style.display = DisplayStyle.None;
            if (restoreHud && canRestore)
            {
                if (defaultUI != null) defaultUI.rootVisualElement.style.display = previousHudDisplay;
                if (joystick != null) joystick.EnableJoystick();
                openButton?.Focus();
            }
        }

        private void OnPlayerStateChanged(PlayerStates state) => Hide(state == PlayerStates.StandardState);
        private void OnMapCaptured() { if (IsOpen) RefreshImageAndMarker(); }
        private void OnMapGeometryChanged(GeometryChangedEvent evt) => FitMap();

        private void RefreshImageAndMarker()
        {
            mapImage.image = capture.IsReady ? capture.Texture : null;
            marker.style.display = DisplayStyle.None;
            status.text = "Kaart wordt geladen...";
            if (!capture.IsReady) return;
            FitMap();
            status.text = "Je positie op het moment dat je de kaart opende.";
            if (!hasPlayerPosition) { status.text = "Spelerpositie niet beschikbaar."; return; }
            Vector2 point = capture.WorldToMapPoint(openedPlayerPosition);
            if (point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1)
            { status.text = "Je bevindt je buiten het kaartgebied."; return; }
            marker.style.left = Length.Percent(point.x * 100);
            marker.style.top = Length.Percent(point.y * 100);
            marker.style.display = DisplayStyle.Flex;
            FitMap();
        }

        private void FitMap()
        {
            // Fit rectangular captures without stretching; the marker shares the image rectangle.
            float aspect = capture.Texture != null ? (float)capture.Texture.width / capture.Texture.height : 1f;
            float width = Mathf.Min(mapHost.contentRect.width, mapHost.contentRect.height * aspect);
            if (float.IsNaN(width) || width <= 0) return;
            mapFrame.style.width = width;
            mapFrame.style.height = width / aspect;
        }

        private void OnEnable()
        {
            if (openButton != null) openButton.style.display = DisplayStyle.Flex;
        }

        private void OnDisable()
        {
            Hide(true);
            if (openButton != null) openButton.style.display = DisplayStyle.None;
        }

        private void OnDestroy()
        {
            Hide(false);
            if (capture != null) capture.Captured -= OnMapCaptured;
            if (openButton != null)
            {
                openButton.clicked -= Open;
                openButton.style.display = DisplayStyle.None;
            }
            if (closeButton != null) closeButton.clicked -= Close;
            mapHost?.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
        }
    }
}
