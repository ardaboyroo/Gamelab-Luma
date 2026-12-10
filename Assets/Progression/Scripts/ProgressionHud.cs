using UnityEngine;
using UIE = UnityEngine.UIElements;

namespace Luma.Progression
{
    /// Top-left corner while walking around: level badge + XP bar, gold, the current task and a 'Winkel' button.
    /// Put it on a GameObject with a UIDocument (e.g. the same one as the PickupPopup).
    [RequireComponent(typeof(UIE.UIDocument))]
    public class ProgressionHud : MonoBehaviour
    {
        [Tooltip("Leave empty to use the ShopUI in the scene. Without a shop the button is hidden.")]
        public ShopUI shop;
        public bool showTask = true;
        [Tooltip("Gold is shown in the shop; turn on to also show it here.")]
        public bool showGold = false;
        [Tooltip("The shop is opened from the menu; turn on for an extra button here.")]
        public bool showShopButton = false;

        [Header("Look (720 x 1512 reference)")]
        public float top = 40f;
        public float left = 24f;

        static readonly Color Cream = new Color32(255, 246, 214, 255);
        static readonly Color Yellow = new Color32(255, 218, 92, 255);
        static readonly Color Orange = new Color32(248, 175, 44, 255);
        static readonly Color Brown = new Color32(112, 74, 52, 255);
        static readonly Color BrownDark = new Color32(70, 44, 30, 255);
        static readonly Color Green = new Color32(112, 190, 96, 255);
        static readonly Color Gold = new Color32(255, 200, 40, 255);

        UIE.VisualElement _root, _xpFill, _taskBox, _taskFill, _goldBox;
        UIE.Label _level, _xpText, _gold, _taskName, _taskCount;
        UIE.Button _shopBtn;
        int _shownGold = -1, _shownXp = -1, _shownTask = -1;
        string _shownTaskName;

        void OnEnable() => Build();

        void OnDisable()
        {
            _root?.RemoveFromHierarchy();
            _root = null;
        }

        ShopUI Shop => shop != null ? shop : ShopUI.Instance;

        void Build()
        {
            var docRoot = GetComponent<UIE.UIDocument>().rootVisualElement;
            if (docRoot == null) return;
            docRoot.pickingMode = UIE.PickingMode.Ignore;

            _root = new UIE.VisualElement { name = "progression-hud", pickingMode = UIE.PickingMode.Ignore };
            _root.style.position = UIE.Position.Absolute;
            _root.style.top = top;
            _root.style.left = left;
            _root.style.alignItems = UIE.Align.FlexStart;

            // --- level badge + XP bar ---
            var levelRow = Row();
            var badge = Box(Yellow, Brown, 5, 46);
            badge.style.width = 92; badge.style.height = 92;
            badge.style.alignItems = UIE.Align.Center;
            badge.style.justifyContent = UIE.Justify.Center;
            var lv = Text("LEVEL", 15, BrownDark, true);
            lv.style.marginBottom = -6;
            _level = Text("1", 40, BrownDark, true);
            badge.Add(lv);
            badge.Add(_level);
            levelRow.Add(badge);

            var xpCol = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            xpCol.style.marginLeft = 12;
            var bar = Box(Cream, Brown, 4, 14);
            bar.style.width = 230; bar.style.height = 28;
            bar.style.overflow = UIE.Overflow.Hidden;
            _xpFill = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            _xpFill.style.height = Length(100);
            _xpFill.style.width = Length(0);
            _xpFill.style.backgroundColor = Green;
            bar.Add(_xpFill);
            xpCol.Add(bar);
            _xpText = Text("0 / 100 XP", 20, BrownDark, true);
            _xpText.style.marginTop = 4;
            _xpText.style.paddingLeft = 10; _xpText.style.paddingRight = 10;
            _xpText.style.alignSelf = UIE.Align.FlexStart;
            _xpText.style.backgroundColor = new Color(1f, 0.965f, 0.84f, 0.85f);
            _xpText.style.borderTopLeftRadius = 10; _xpText.style.borderTopRightRadius = 10;
            _xpText.style.borderBottomLeftRadius = 10; _xpText.style.borderBottomRightRadius = 10;
            xpCol.Add(_xpText);
            levelRow.Add(xpCol);
            _root.Add(levelRow);

            // --- gold ---
            _goldBox = Box(Orange, Brown, 5, 34);
            _goldBox.style.flexDirection = UIE.FlexDirection.Row;
            _goldBox.style.alignItems = UIE.Align.Center;
            _goldBox.style.height = 64;
            _goldBox.style.marginTop = 10;
            _goldBox.style.paddingLeft = 12; _goldBox.style.paddingRight = 22;
            var coin = Box(Gold, Brown, 4, 18);
            coin.style.width = 36; coin.style.height = 36;
            coin.style.alignItems = UIE.Align.Center;
            coin.style.justifyContent = UIE.Justify.Center;
            coin.Add(Text("G", 18, BrownDark, true));
            _goldBox.Add(coin);
            _gold = Text("0", 30, BrownDark, true);
            _gold.style.marginLeft = 10;
            _goldBox.Add(_gold);
            Animate(_goldBox);
            _root.Add(_goldBox);

            // --- current task ---
            _taskBox = Box(Cream, BrownDark, 4, 20);
            _taskBox.style.marginTop = 10;
            _taskBox.style.paddingLeft = 16; _taskBox.style.paddingRight = 16;
            _taskBox.style.paddingTop = 8; _taskBox.style.paddingBottom = 10;
            _taskBox.style.maxWidth = 340;
            var taskHead = Row();
            taskHead.Add(Text("TAAK", 16, Brown, true));
            _taskCount = Text("0/3", 20, BrownDark, true);
            _taskCount.style.marginLeft = 12;
            taskHead.Add(_taskCount);
            _taskBox.Add(taskHead);
            _taskName = Text("", 22, BrownDark, true);
            _taskName.style.whiteSpace = UIE.WhiteSpace.Normal;
            _taskBox.Add(_taskName);
            var taskBar = Box(new Color32(240, 222, 170, 255), Brown, 0, 6);
            taskBar.style.height = 10;
            taskBar.style.marginTop = 6;
            taskBar.style.overflow = UIE.Overflow.Hidden;
            _taskFill = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            _taskFill.style.height = Length(100);
            _taskFill.style.backgroundColor = Green;
            taskBar.Add(_taskFill);
            _taskBox.Add(taskBar);
            Animate(_taskBox);
            _root.Add(_taskBox);

            // --- shop button ---
            _shopBtn = new UIE.Button(() => Shop?.Open()) { text = "Winkel", name = "hud-shop-btn" };
            var b = _shopBtn.style;
            b.marginTop = 10; b.marginLeft = 0;
            b.height = 64; b.paddingLeft = 30; b.paddingRight = 30;
            b.fontSize = 26; b.unityFontStyleAndWeight = FontStyle.Bold; b.color = BrownDark;
            b.backgroundColor = Yellow;
            SetBorder(_shopBtn, Brown, 5, 32);
            _root.Add(_shopBtn);

            docRoot.Add(_root);
            _shownGold = _shownXp = _shownTask = -1;
            _shownTaskName = null;
        }

        void Update()
        {
            if (_root == null || _root.panel == null) { Build(); if (_root == null) return; }

            var player = PlayerService.Instance != null ? PlayerService.Instance.LocalPlayer : null;
            bool visible = player == null || player.StateManager == null || player.StateManager.CurrentState == PlayerStates.StandardState;
            if (Shop != null && Shop.IsOpen) visible = false;
            _root.style.display = visible ? UIE.DisplayStyle.Flex : UIE.DisplayStyle.None;
            if (!visible) return;

            _shopBtn.style.display = showShopButton && Shop != null ? UIE.DisplayStyle.Flex : UIE.DisplayStyle.None;
            _goldBox.style.display = showGold ? UIE.DisplayStyle.Flex : UIE.DisplayStyle.None;

            int gold = PlayerProgress.Gold;
            if (gold != _shownGold)
            {
                if (_shownGold >= 0) Bump(_goldBox);
                _shownGold = gold;
                _gold.text = gold.ToString();
            }

            int xp = PlayerProgress.TotalXp;
            if (xp != _shownXp)
            {
                _shownXp = xp;
                _level.text = PlayerProgress.Level.ToString();
                if (PlayerProgress.IsMaxLevel)
                {
                    _xpFill.style.width = Length(100);
                    _xpText.text = "Max level";
                }
                else
                {
                    int into = PlayerProgress.XpIntoLevel, need = Mathf.Max(1, PlayerProgress.XpForThisLevel);
                    _xpFill.style.width = Length(100f * into / need);
                    _xpText.text = into + " / " + need + " XP";
                }
            }

            var tracker = QuestTracker.Instance;
            var quest = showTask && tracker != null ? tracker.CurrentQuest : null;
            _taskBox.style.display = quest != null ? UIE.DisplayStyle.Flex : UIE.DisplayStyle.None;
            if (quest != null)
            {
                string name = QuestTracker.Name(quest.Definition);
                if (quest.CurrentAmount != _shownTask || name != _shownTaskName)
                {
                    if (name == _shownTaskName) Bump(_taskBox);
                    _shownTask = quest.CurrentAmount;
                    _shownTaskName = name;
                    _taskName.text = name;
                    _taskCount.text = quest.CurrentAmount + "/" + quest.TargetAmount;
                    _taskFill.style.width = Length(100f * quest.NormalizedProgress);
                }
            }
        }

        // ---------- small helpers ----------
        static UIE.Length Length(float percent) => new UIE.Length(Mathf.Clamp(percent, 0f, 100f), UIE.LengthUnit.Percent);

        static UIE.VisualElement Row()
        {
            var r = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            r.style.flexDirection = UIE.FlexDirection.Row;
            r.style.alignItems = UIE.Align.Center;
            return r;
        }

        static UIE.Label Text(string text, float size, Color color, bool bold)
        {
            var l = new UIE.Label(text) { pickingMode = UIE.PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = color;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            return l;
        }

        static UIE.VisualElement Box(Color fill, Color border, float borderWidth, float radius)
        {
            var e = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            e.style.backgroundColor = fill;
            SetBorder(e, border, borderWidth, radius);
            return e;
        }

        internal static void SetBorder(UIE.VisualElement e, Color c, float w, float r)
        {
            var s = e.style;
            s.borderTopWidth = w; s.borderBottomWidth = w; s.borderLeftWidth = w; s.borderRightWidth = w;
            s.borderTopColor = c; s.borderBottomColor = c; s.borderLeftColor = c; s.borderRightColor = c;
            s.borderTopLeftRadius = r; s.borderTopRightRadius = r; s.borderBottomLeftRadius = r; s.borderBottomRightRadius = r;
        }

        static void Animate(UIE.VisualElement e)
        {
            e.style.transitionProperty = new System.Collections.Generic.List<UIE.StylePropertyName> { new UIE.StylePropertyName("scale") };
            e.style.transitionDuration = new System.Collections.Generic.List<UIE.TimeValue> { new UIE.TimeValue(0.12f) };
        }

        static void Bump(UIE.VisualElement e)
        {
            e.style.scale = new UIE.Scale(new Vector3(1.15f, 1.15f, 1f));
            e.schedule.Execute(() => e.style.scale = new UIE.Scale(Vector3.one)).StartingIn(80);
        }
    }
}
