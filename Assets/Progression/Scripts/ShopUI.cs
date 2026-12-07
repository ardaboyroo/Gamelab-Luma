using Luma.Interaction;
using UnityEngine;
using UIE = UnityEngine.UIElements;

namespace Luma.Progression
{
    /// The shop screen: a list of everything in the ShopCatalog with price, required level and a buy button.
    /// Opened with the 'Winkel' button in the menu (Menu.uxml, name 'shop-btn'), or ShopUI.Instance.Open() from code.
    /// While it is open the player can't walk.
    [RequireComponent(typeof(UIE.UIDocument))]
    public class ShopUI : MonoBehaviour
    {
        public static ShopUI Instance { get; private set; }

        public string title = "Winkel";
        [Tooltip("Name of the button in any UI (e.g. the menu) that opens the shop.")]
        public string menuButtonName = "shop-btn";
        public string boughtFormat = "Gekocht: {0}!";

        static readonly Color Cream = new Color32(255, 246, 214, 255);
        static readonly Color CreamDark = new Color32(240, 222, 170, 255);
        static readonly Color Yellow = new Color32(255, 218, 92, 255);
        static readonly Color Brown = new Color32(112, 74, 52, 255);
        static readonly Color BrownDark = new Color32(70, 44, 30, 255);
        static readonly Color Green = new Color32(112, 190, 96, 255);
        static readonly Color Grey = new Color32(205, 196, 176, 255);
        static readonly Color Red = new Color32(190, 60, 40, 255);

        public bool IsOpen { get; private set; }

        UIE.VisualElement _overlay;
        UIE.ScrollView _list;
        UIE.Label _wallet, _level;
        UIE.Button _hookedButton;
        bool _restoreState;
        PlayerStates _stateBefore;

        void Awake() => Instance = this;

        // Hook up the menu's 'Winkel' button (the menu can rebuild its UI, so check again when it changes).
        void Update()
        {
            if (_hookedButton != null && _hookedButton.panel != null) return;
            _hookedButton = null;
            foreach (var doc in FindObjectsByType<UIE.UIDocument>(FindObjectsSortMode.None))
            {
                var root = doc.rootVisualElement;
                var btn = root != null ? UIE.UQueryExtensions.Q<UIE.Button>(root, menuButtonName) : null;
                if (btn == null || btn.panel == null) continue;
                btn.clicked -= Open;
                btn.clicked += Open;
                _hookedButton = btn;
                break;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnDisable()
        {
            if (IsOpen) Close();
        }

        public void Open()
        {
            if (IsOpen) return;
            var root = GetComponent<UIE.UIDocument>().rootVisualElement;
            if (root == null) return;

            IsOpen = true;
            BuildOverlay(root);
            Refill();

            // pause walking while shopping
            _restoreState = false;
            var states = States();
            if (states != null && states.CurrentState != PlayerStates.DialogueState)
            {
                _stateBefore = states.CurrentState;
                _restoreState = true;
                states.ChangePlayerState(PlayerStates.DialogueState);
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _overlay?.RemoveFromHierarchy();
            _overlay = null;

            var states = States();
            if (_restoreState && states != null && states.CurrentState == PlayerStates.DialogueState)
                states.ChangePlayerState(_stateBefore);
            _restoreState = false;
        }

        static PlayerStateManager States() =>
            PlayerService.Instance != null && PlayerService.Instance.LocalPlayer != null
                ? PlayerService.Instance.LocalPlayer.StateManager : null;

        // ---------- building ----------
        void BuildOverlay(UIE.VisualElement root)
        {
            _overlay = new UIE.VisualElement { name = "shop-overlay" };   // picks: blocks taps on the world
            var o = _overlay.style;
            o.position = UIE.Position.Absolute;
            o.left = 0; o.right = 0; o.top = 0; o.bottom = 0;
            o.backgroundColor = new Color(0f, 0f, 0f, 0.4f);
            o.alignItems = UIE.Align.Center;
            o.justifyContent = UIE.Justify.Center;

            var card = new UIE.VisualElement();
            var c = card.style;
            c.width = new UIE.Length(90, UIE.LengthUnit.Percent);
            c.maxWidth = 660;
            c.height = new UIE.Length(78, UIE.LengthUnit.Percent);
            c.paddingTop = 64; c.paddingBottom = 28; c.paddingLeft = 26; c.paddingRight = 26;
            c.backgroundColor = Cream;
            ProgressionHud.SetBorder(card, BrownDark, 6, 36);

            var plate = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            plate.style.position = UIE.Position.Absolute;
            plate.style.top = -40;
            plate.style.alignSelf = UIE.Align.Center;
            plate.style.paddingLeft = 48; plate.style.paddingRight = 48; plate.style.paddingTop = 6; plate.style.paddingBottom = 6;
            plate.style.backgroundColor = Brown;
            ProgressionHud.SetBorder(plate, CreamDark, 5, 18);
            plate.Add(Text(title, 40, Cream, true));
            card.Add(plate);

            // gold (big) + level
            var top = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            top.style.flexDirection = UIE.FlexDirection.Row;
            top.style.alignItems = UIE.Align.Center;
            top.style.justifyContent = UIE.Justify.Center;
            top.style.marginBottom = 18;
            var goldPill = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            goldPill.style.flexDirection = UIE.FlexDirection.Row;
            goldPill.style.alignItems = UIE.Align.Center;
            goldPill.style.height = 70;
            goldPill.style.paddingLeft = 12; goldPill.style.paddingRight = 26;
            goldPill.style.backgroundColor = (Color)new Color32(248, 175, 44, 255);
            ProgressionHud.SetBorder(goldPill, Brown, 5, 35);
            var coin = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            coin.style.width = 42; coin.style.height = 42;
            coin.style.alignItems = UIE.Align.Center; coin.style.justifyContent = UIE.Justify.Center;
            coin.style.backgroundColor = (Color)new Color32(255, 200, 40, 255);
            ProgressionHud.SetBorder(coin, Brown, 4, 21);
            coin.Add(Text("G", 22, BrownDark, true));
            goldPill.Add(coin);
            _wallet = Text("0", 36, BrownDark, true);
            _wallet.style.marginLeft = 10;
            goldPill.Add(_wallet);
            goldPill.Add(Text(" goud", 24, BrownDark, true));
            top.Add(goldPill);
            _level = Text("", 24, Brown, true);
            _level.style.marginLeft = 18;
            top.Add(_level);
            card.Add(top);

            _list = new UIE.ScrollView(UIE.ScrollViewMode.Vertical);
            _list.style.flexGrow = 1;
            _list.verticalScrollerVisibility = UIE.ScrollerVisibility.Hidden;
            _list.horizontalScrollerVisibility = UIE.ScrollerVisibility.Hidden;
            _list.touchScrollBehavior = UIE.ScrollView.TouchScrollBehavior.Elastic;
            card.Add(_list);

            var back = new UIE.Button(Close) { text = "Terug" };
            StyleButton(back, Yellow, BrownDark);
            back.style.height = 84;
            back.style.marginTop = 18;
            back.style.fontSize = 32;
            card.Add(back);

            _overlay.Add(card);
            root.Add(_overlay);
        }

        void Refill()
        {
            if (_list == null) return;
            _wallet.text = PlayerProgress.Gold.ToString();
            _level.text = "Level " + PlayerProgress.Level;
            _list.Clear();

            var items = Shop.Items;
            if (items.Count == 0)
            {
                _list.Add(Text("De winkel is nog leeg.", 26, Brown, false));
                return;
            }

            foreach (var item in items)
                if (item != null && item.Target != null) _list.Add(MakeRow(item));
        }

        UIE.VisualElement MakeRow(ShopItem item)
        {
            var row = new UIE.VisualElement();
            var r = row.style;
            r.flexDirection = UIE.FlexDirection.Row;
            r.alignItems = UIE.Align.Center;
            r.marginBottom = 14;
            r.paddingLeft = 14; r.paddingRight = 14; r.paddingTop = 12; r.paddingBottom = 12;
            r.backgroundColor = Color.white;
            ProgressionHud.SetBorder(row, Brown, 4, 24);

            // picture
            var pic = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            pic.style.width = 96; pic.style.height = 96;
            pic.style.flexShrink = 0;
            pic.style.backgroundColor = CreamDark;
            ProgressionHud.SetBorder(pic, CreamDark, 0, 18);
            if (item.IconSprite != null) pic.style.backgroundImage = new UIE.StyleBackground(item.IconSprite);
            else if (item.IconTexture != null) pic.style.backgroundImage = new UIE.StyleBackground(item.IconTexture);
            pic.style.backgroundSize = new UIE.BackgroundSize(UIE.BackgroundSizeType.Contain);
            row.Add(pic);

            // name + info
            var mid = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            mid.style.flexGrow = 1;
            mid.style.flexShrink = 1;
            mid.style.marginLeft = 16;
            var name = Text(item.DisplayName, 28, BrownDark, true);
            name.style.whiteSpace = UIE.WhiteSpace.Normal;
            mid.Add(name);
            string info = item.CategoryLabel + (item.requiredLevel > 1 ? "   ·   vanaf level " + item.requiredLevel : "");
            mid.Add(Text(info, 20, Brown, false));
            row.Add(mid);

            // buy button
            var state = Shop.Check(item);
            var buy = new UIE.Button(() => OnBuy(item));
            buy.style.flexShrink = 0;
            buy.style.width = 160;
            buy.style.height = 72;
            buy.style.fontSize = 24;
            switch (state)
            {
                case BuyResult.AlreadyOwned:
                    buy.text = "Gekocht";
                    StyleButton(buy, Green, Color.white);
                    buy.SetEnabled(false);
                    break;
                case BuyResult.LevelTooLow:
                    buy.text = "Level " + item.requiredLevel;
                    StyleButton(buy, Grey, Brown);
                    buy.SetEnabled(false);
                    break;
                case BuyResult.NotEnoughGold:
                    buy.text = item.price + " goud";
                    StyleButton(buy, Grey, Red);
                    buy.SetEnabled(false);
                    break;
                default:
                    buy.text = item.price + " goud";
                    StyleButton(buy, Yellow, BrownDark);
                    break;
            }
            row.Add(buy);
            return row;
        }

        void OnBuy(ShopItem item)
        {
            if (Shop.Buy(item) == BuyResult.Ok)
                PickupPopup.Instance?.ShowMessage(string.Format(boughtFormat, item.DisplayName));
            Refill();
        }

        // ---------- helpers ----------
        static UIE.Label Text(string text, float size, Color color, bool bold)
        {
            var l = new UIE.Label(text) { pickingMode = UIE.PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = color;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            l.style.paddingLeft = 0; l.style.paddingRight = 0;
            return l;
        }

        static void StyleButton(UIE.Button b, Color fill, Color text)
        {
            b.style.backgroundColor = fill;
            b.style.color = text;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.marginLeft = 0; b.style.marginRight = 0;
            b.style.opacity = 1f;
            ProgressionHud.SetBorder(b, Brown, 5, 36);
        }
    }
}
