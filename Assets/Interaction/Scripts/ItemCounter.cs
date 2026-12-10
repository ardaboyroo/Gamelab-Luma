using UnityEngine;
using UIE = UnityEngine.UIElements;

namespace Luma.Interaction
{
    /// Counter in the top-right corner: an icon with how many of one item the player has (e.g. apples).
    /// Put it on a GameObject with a UIDocument (e.g. next to the PickupPopup). Only visible while walking around.
    [RequireComponent(typeof(UIE.UIDocument))]
    public class ItemCounter : MonoBehaviour
    {
        [Tooltip("Which item to count (the Item Id on the ItemPickups).")]
        public string itemId = "apple";
        [Tooltip("Picture in front of the number. Empty = a simple red apple drawn in code.")]
        public Sprite icon;
        [Tooltip("Show the counter even when you have none yet.")]
        public bool showWhenZero = true;

        [Header("Look (720 x 1512 reference)")]
        public float top = 40f;
        public float right = 24f;
        public float fontSize = 38f;

        static readonly Color Orange = new Color32(248, 175, 44, 255);
        static readonly Color Brown = new Color32(112, 74, 52, 255);
        static readonly Color BrownDark = new Color32(70, 44, 30, 255);
        static readonly Color AppleRed = new Color32(214, 40, 34, 255);
        static readonly Color LeafGreen = new Color32(92, 168, 60, 255);

        UIE.VisualElement _box;
        UIE.Label _label;

        void OnEnable()
        {
            PlayerInventory.Changed += OnChanged;
            Build();
            Refresh(false);
        }

        void OnDisable()
        {
            PlayerInventory.Changed -= OnChanged;
            _box?.RemoveFromHierarchy();
            _box = null;
        }

        void Build()
        {
            var root = GetComponent<UIE.UIDocument>().rootVisualElement;
            if (root == null) return;
            root.pickingMode = UIE.PickingMode.Ignore;

            _box = new UIE.VisualElement { name = "item-counter", pickingMode = UIE.PickingMode.Ignore };
            var s = _box.style;
            s.position = UIE.Position.Absolute;
            s.top = top;
            s.right = right;
            s.flexDirection = UIE.FlexDirection.Row;
            s.alignItems = UIE.Align.Center;
            s.minWidth = 130;
            s.height = 76;
            s.paddingLeft = 16; s.paddingRight = 26;
            s.backgroundColor = Orange;
            s.borderTopWidth = 5; s.borderBottomWidth = 5; s.borderLeftWidth = 5; s.borderRightWidth = 5;
            s.borderTopColor = Brown; s.borderBottomColor = Brown; s.borderLeftColor = Brown; s.borderRightColor = Brown;
            s.borderTopLeftRadius = 38; s.borderTopRightRadius = 38; s.borderBottomLeftRadius = 38; s.borderBottomRightRadius = 38;
            s.transitionProperty = new System.Collections.Generic.List<UIE.StylePropertyName> { new UIE.StylePropertyName("scale") };
            s.transitionDuration = new System.Collections.Generic.List<UIE.TimeValue> { new UIE.TimeValue(0.12f) };

            _box.Add(MakeIcon());

            _label = new UIE.Label("0") { pickingMode = UIE.PickingMode.Ignore };
            _label.style.fontSize = fontSize;
            _label.style.color = BrownDark;
            _label.style.unityFontStyleAndWeight = FontStyle.Bold;
            _label.style.marginLeft = 10;
            _label.style.paddingLeft = 0; _label.style.paddingRight = 0;
            _box.Add(_label);

            root.Add(_box);
        }

        UIE.VisualElement MakeIcon()
        {
            var holder = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            holder.style.width = 62;
            holder.style.height = 62;
            holder.style.scale = new UIE.Scale(new Vector3(0.8f, 0.8f, 1f));
            holder.style.marginLeft = -6; holder.style.marginRight = -6;

            if (icon != null)
            {
                holder.style.backgroundImage = new UIE.StyleBackground(icon);
                holder.style.backgroundSize = new UIE.BackgroundSize(UIE.BackgroundSizeType.Contain);
                return holder;
            }

            // simple drawn apple: red round body, brown stem, green leaf
            var body = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            body.style.position = UIE.Position.Absolute;
            body.style.left = 4; body.style.right = 4; body.style.top = 12; body.style.bottom = 0;
            body.style.backgroundColor = AppleRed;
            body.style.borderTopLeftRadius = 26; body.style.borderTopRightRadius = 26;
            body.style.borderBottomLeftRadius = 24; body.style.borderBottomRightRadius = 24;
            holder.Add(body);

            var stem = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            stem.style.position = UIE.Position.Absolute;
            stem.style.left = 28; stem.style.top = 2; stem.style.width = 6; stem.style.height = 16;
            stem.style.backgroundColor = BrownDark;
            stem.style.borderTopLeftRadius = 3; stem.style.borderTopRightRadius = 3;
            holder.Add(stem);

            var leaf = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            leaf.style.position = UIE.Position.Absolute;
            leaf.style.left = 34; leaf.style.top = 2; leaf.style.width = 18; leaf.style.height = 11;
            leaf.style.backgroundColor = LeafGreen;
            leaf.style.borderTopLeftRadius = 9; leaf.style.borderBottomRightRadius = 9;
            holder.Add(leaf);
            return holder;
        }

        void OnChanged(string id, int added, int total)
        {
            if (id == itemId) Refresh(true);
        }

        void Refresh(bool bump)
        {
            if (_box == null) return;
            int n = PlayerInventory.Count(itemId);
            _label.text = n.ToString();
            if (bump)
            {
                _box.style.scale = new UIE.Scale(new Vector3(1.2f, 1.2f, 1f));
                _box.schedule.Execute(() => { if (_box != null) _box.style.scale = new UIE.Scale(Vector3.one); }).StartingIn(80);
            }
        }

        void Update()
        {
            if (_box == null || _box.panel == null) { Build(); Refresh(false); if (_box == null) return; }

            bool visible = showWhenZero || PlayerInventory.Count(itemId) > 0;
            var player = PlayerService.Instance != null ? PlayerService.Instance.LocalPlayer : null;
            if (player != null && player.StateManager != null && player.StateManager.CurrentState != PlayerStates.StandardState) visible = false;
            _box.style.display = visible ? UIE.DisplayStyle.Flex : UIE.DisplayStyle.None;
        }
    }
}
