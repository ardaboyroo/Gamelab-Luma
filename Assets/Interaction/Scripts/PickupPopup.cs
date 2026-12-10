using System.Collections.Generic;
using UnityEngine;
using UIE = UnityEngine.UIElements;

namespace Luma.Interaction
{
    /// Little "1x appel opgepakt" messages at the top of the screen.
    /// Picking up the same item again while its message is still showing just raises the number.
    /// Put on a GameObject with a UIDocument (the source asset can stay empty, the messages are built in code).
    [RequireComponent(typeof(UIE.UIDocument))]
    public class PickupPopup : MonoBehaviour
    {
        public static PickupPopup Instance { get; private set; }

        [Tooltip("{0} = amount, {1} = item name.")]
        public string messageFormat = "{0}x {1} opgepakt";
        [Tooltip("Seconds a message stays fully visible.")]
        [Min(0.2f)] public float showTime = 2f;
        [Min(0.05f)] public float fadeTime = 0.35f;
        [Min(1)] public int maxMessages = 4;

        [Header("Look (720 x 1512 reference)")]
        [Tooltip("Distance from the top of the screen. Keep it below the HUD in the top-left.")]
        public float topOffset = 400f;
        public float fontSize = 30f;
        public Sprite icon;   // optional picture in front of the text

        static readonly Color Cream = new Color32(255, 246, 214, 255);
        static readonly Color BrownDark = new Color32(70, 44, 30, 255);

        class Toast
        {
            public string itemId;
            public string itemName;
            public int amount;
            public float timeLeft;
            public UIE.VisualElement root;
            public UIE.Label label;
        }

        readonly List<Toast> _toasts = new();
        UIE.VisualElement _stack;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            PlayerInventory.Changed += OnInventoryChanged;
            Build();
        }

        void OnDisable()
        {
            PlayerInventory.Changed -= OnInventoryChanged;
        }

        void Build()
        {
            var root = GetComponent<UIE.UIDocument>().rootVisualElement;
            if (root == null) return;
            root.pickingMode = UIE.PickingMode.Ignore;

            _stack = new UIE.VisualElement { name = "pickup-popups", pickingMode = UIE.PickingMode.Ignore };
            _stack.style.position = UIE.Position.Absolute;
            _stack.style.left = 0;
            _stack.style.right = 0;
            _stack.style.top = topOffset;
            _stack.style.alignItems = UIE.Align.Center;
            root.Add(_stack);
        }

        // Each pickup adds to the inventory; the inventory tells us, so this also works for items added from code.
        void OnInventoryChanged(string itemId, int added, int total)
        {
            if (added <= 0) return;
            Show(itemId, ItemNames.Get(itemId), added);
        }

        /// A free-text message in the same style (e.g. "Taak voltooid!"). Never merged with other messages.
        public void ShowMessage(string text) => Show(null, text, 0, text);

        public void Show(string itemId, string itemName, int amount) => Show(itemId, itemName, amount, null);

        void Show(string itemId, string itemName, int amount, string fixedText)
        {
            if (_stack == null || _stack.panel == null) Build();
            if (_stack == null) return;

            // same item still on screen: count up instead of adding a new line
            foreach (var t in _toasts)
            {
                if (itemId == null || t.itemId != itemId) continue;
                t.amount += amount;
                t.timeLeft = showTime + fadeTime;
                t.label.text = string.Format(messageFormat, t.amount, t.itemName);
                t.root.style.opacity = 1f;
                Pop(t.root);
                return;
            }

            var toast = new Toast { itemId = itemId, itemName = itemName, amount = amount, timeLeft = showTime + fadeTime };

            var box = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            box.style.flexDirection = UIE.FlexDirection.Row;
            box.style.alignItems = UIE.Align.Center;
            box.style.marginBottom = 10;
            box.style.maxWidth = new UIE.Length(92, UIE.LengthUnit.Percent);
            box.style.paddingLeft = 28; box.style.paddingRight = 28;
            box.style.paddingTop = 10; box.style.paddingBottom = 10;
            box.style.backgroundColor = Cream;
            box.style.borderTopWidth = 5; box.style.borderBottomWidth = 5;
            box.style.borderLeftWidth = 5; box.style.borderRightWidth = 5;
            box.style.borderTopColor = BrownDark; box.style.borderBottomColor = BrownDark;
            box.style.borderLeftColor = BrownDark; box.style.borderRightColor = BrownDark;
            box.style.borderTopLeftRadius = 22; box.style.borderTopRightRadius = 22;
            box.style.borderBottomLeftRadius = 22; box.style.borderBottomRightRadius = 22;
            box.style.transitionProperty = new List<UIE.StylePropertyName> { new UIE.StylePropertyName("scale") };
            box.style.transitionDuration = new List<UIE.TimeValue> { new UIE.TimeValue(0.12f) };

            if (icon != null && fixedText == null)
            {
                var img = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
                img.style.width = fontSize * 1.3f;
                img.style.height = fontSize * 1.3f;
                img.style.marginRight = 18;
                img.style.backgroundImage = new UIE.StyleBackground(icon);
                img.style.backgroundSize = new UIE.BackgroundSize(UIE.BackgroundSizeType.Contain);
                box.Add(img);
            }

            var label = new UIE.Label(fixedText ?? string.Format(messageFormat, amount, itemName)) { pickingMode = UIE.PickingMode.Ignore };
            label.style.fontSize = fontSize;
            label.style.color = BrownDark;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginLeft = 0; label.style.marginRight = 0;
            label.style.paddingLeft = 0; label.style.paddingRight = 0;
            label.style.whiteSpace = UIE.WhiteSpace.Normal;
            label.style.flexShrink = 1;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            box.Add(label);

            toast.root = box;
            toast.label = label;
            _stack.Insert(0, box);   // newest on top
            _toasts.Add(toast);
            Pop(box);

            while (_toasts.Count > maxMessages) Remove(_toasts[0]);
        }

        static void Pop(UIE.VisualElement e)
        {
            e.style.scale = new UIE.Scale(new Vector3(1.15f, 1.15f, 1f));
            e.schedule.Execute(() => e.style.scale = new UIE.Scale(Vector3.one)).StartingIn(60);
        }

        void Update()
        {
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var t = _toasts[i];
                t.timeLeft -= Time.unscaledDeltaTime;
                if (t.timeLeft <= 0f) { Remove(t); continue; }
                if (t.timeLeft < fadeTime) t.root.style.opacity = t.timeLeft / fadeTime;
            }
        }

        void Remove(Toast t)
        {
            t.root.RemoveFromHierarchy();
            _toasts.Remove(t);
        }
    }

    /// Display names for item ids, filled in by the ItemPickups in the scene.
    public static class ItemNames
    {
        static readonly Dictionary<string, string> names = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => names.Clear();

        public static void Register(string itemId, string displayName)
        {
            if (!string.IsNullOrEmpty(itemId) && !string.IsNullOrEmpty(displayName)) names[itemId] = displayName;
        }

        public static string Get(string itemId) =>
            itemId != null && names.TryGetValue(itemId, out var n) ? n : itemId;
    }
}
