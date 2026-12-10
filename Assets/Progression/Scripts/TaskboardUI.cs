using System.Collections.Generic;
using Luma.Taskboard;
using UnityEngine;
using UIE = UnityEngine.UIElements;

namespace Luma.Progression
{
    /// The taskboard screen ("Task Progression"): Daily / Weekly tabs, a progress bar per task and 'Claim all'.
    /// Built in code on a UIDocument; images are Sprites (no unicode symbols).
    /// Opened by tapping the taskboard (TaskboardInteractable) or TaskboardUI.Instance.Open().
    [RequireComponent(typeof(UIE.UIDocument))]
    public class TaskboardUI : MonoBehaviour
    {
        public static TaskboardUI Instance { get; private set; }

        [Header("Images")]
        public Sprite background;
        public Sprite appleIcon;
        public Sprite backArrowIcon;
        public Sprite menuIcon;

        [Header("Texts")]
        public string title = "Task Progression";
        public string subtitle = "Complete your tasks to obtain Apples";
        public string taskLabelFormat = "Task {0}: {1}";
        public string noTasksText = "No tasks right now.";
        public string noWeeklyText = "No weekly tasks yet.";

        // colours from the design
        static readonly Color Yellow = new Color32(255, 218, 91, 255);
        static readonly Color Brown = new Color32(179, 91, 43, 255);
        static readonly Color TabActive = new Color32(105, 222, 184, 255);
        static readonly Color TabInactive = new Color32(87, 202, 176, 255);
        static readonly Color TabInactiveText = new Color32(122, 234, 197, 255);
        static readonly Color Card = new Color32(236, 254, 232, 255);
        static readonly Color Teal = new Color32(105, 222, 184, 255);
        static readonly Color TealText = new Color32(28, 134, 150, 255);
        static readonly Color Orange = new Color32(248, 175, 44, 255);
        static readonly Color Pink = new Color32(246, 114, 163, 255);

        public bool IsOpen { get; private set; }

        UIE.VisualElement _root, _list;
        UIE.Label _subtitle;
        UIE.Button _daily, _weekly, _claimAll;
        bool _showWeekly;
        bool _restoreState;
        PlayerStates _stateBefore;
        QuestTracker _tracker;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_tracker != null) _tracker.Changed -= Refill;
        }

        void OnDisable()
        {
            if (IsOpen) Close();
        }

        public void Open()
        {
            if (IsOpen) return;
            var docRoot = GetComponent<UIE.UIDocument>().rootVisualElement;
            if (docRoot == null) return;
            IsOpen = true;
            _showWeekly = false;
            Build(docRoot);

            _tracker = QuestTracker.Instance;
            if (_tracker != null) _tracker.Changed += Refill;
            Refill();

            var states = States();
            _restoreState = false;
            if (states != null && states.CurrentState != PlayerStates.DialogueState)
            {
                _stateBefore = states.CurrentState;
                _restoreState = true;
                states.ChangePlayerState(PlayerStates.DialogueState);   // no walking while the board is open
            }
        }

        public void Close() => Close(true);

        void Close(bool restoreState)
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_tracker != null) { _tracker.Changed -= Refill; _tracker = null; }
            _root?.RemoveFromHierarchy();
            _root = null;

            var states = States();
            if (restoreState && _restoreState && states != null && states.CurrentState == PlayerStates.DialogueState)
                states.ChangePlayerState(_stateBefore);
            _restoreState = false;
        }

        void OpenMenu()
        {
            Close(false);
            var states = States();
            if (states != null) states.ChangePlayerState(PlayerStates.MenuState);
        }

        static PlayerStateManager States() =>
            PlayerService.Instance != null && PlayerService.Instance.LocalPlayer != null
                ? PlayerService.Instance.LocalPlayer.StateManager : null;

        // ---------- layout (720 x 1512 reference, like the other menus) ----------
        void Build(UIE.VisualElement docRoot)
        {
            _root = new UIE.VisualElement { name = "taskboard" };          // picks: blocks taps on the world
            Fill(_root);
            _root.style.backgroundColor = Color.white;
            if (background != null)
            {
                var bg = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
                Fill(bg);
                bg.style.backgroundImage = new UIE.StyleBackground(background);
                bg.style.backgroundSize = new UIE.BackgroundSize(UIE.BackgroundSizeType.Cover);
                _root.Add(bg);
            }
            else _root.style.backgroundColor = Yellow;

            // Menu button (top right)
            var menu = PillButton(OpenMenu, Orange, 150, 60);
            menu.style.position = UIE.Position.Absolute;
            menu.style.top = 40; menu.style.right = 28;
            menu.Add(Icon(menuIcon, 30, 22));
            var menuText = Text("Menu", 28, Color.white);
            menuText.style.marginLeft = 10;
            menu.Add(menuText);
            _root.Add(menu);

            // Title
            var titleLabel = Text(title, 62, Brown);
            titleLabel.style.position = UIE.Position.Absolute;
            titleLabel.style.top = 150; titleLabel.style.left = 0; titleLabel.style.right = 0;
            titleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _root.Add(titleLabel);

            // Card
            var card = new UIE.VisualElement { name = "taskboard-card" };
            card.style.position = UIE.Position.Absolute;
            card.style.left = 26; card.style.right = 26; card.style.top = 400; card.style.bottom = 150;
            card.style.backgroundColor = Card;
            Border(card, Teal, 8, 40);
            card.style.paddingTop = 70; card.style.paddingLeft = 40; card.style.paddingRight = 40; card.style.paddingBottom = 30;
            _root.Add(card);

            // Tabs sit on the top edge of the card
            _weekly = TabButton("Weekly", () => SetTab(true));
            _weekly.style.left = 305; _weekly.style.top = 322; _weekly.style.width = 220; _weekly.style.height = 96;
            _root.Add(_weekly);
            _daily = TabButton("Daily", () => SetTab(false));
            _daily.style.left = 42; _daily.style.top = 310; _daily.style.width = 245; _daily.style.height = 122;
            _root.Add(_daily);

            _subtitle = Text(subtitle, 34, TealText);
            _subtitle.style.whiteSpace = UIE.WhiteSpace.Normal;
            _subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            _subtitle.style.marginBottom = 40;
            card.Add(_subtitle);

            var scroll = new UIE.ScrollView(UIE.ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.verticalScrollerVisibility = UIE.ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = UIE.ScrollerVisibility.Hidden;
            scroll.touchScrollBehavior = UIE.ScrollView.TouchScrollBehavior.Elastic;
            card.Add(scroll);
            _list = scroll.contentContainer;

            // Back (bottom left)
            var back = PillButton(Close, Orange, 195, 72);
            back.style.position = UIE.Position.Absolute;
            back.style.left = 36; back.style.bottom = 40;
            back.Add(Icon(backArrowIcon, 40, 38));
            var backText = Text("Back", 34, Color.white);
            backText.style.marginLeft = 12;
            back.Add(backText);
            _root.Add(back);

            // Claim all (bottom right)
            _claimAll = PillButton(ClaimAll, Pink, 270, 92);
            _claimAll.style.position = UIE.Position.Absolute;
            _claimAll.style.right = 54; _claimAll.style.bottom = 36;
            _claimAll.Add(Text("Claim all", 42, Color.white));
            _root.Add(_claimAll);

            docRoot.Add(_root);
            SetTab(false);
        }

        void SetTab(bool weekly)
        {
            _showWeekly = weekly;
            StyleTab(_daily, !weekly);
            StyleTab(_weekly, weekly);
            // the active tab is drawn on top
            if (weekly) _weekly.BringToFront(); else _daily.BringToFront();
            Refill();
        }

        void Refill()
        {
            if (_list == null) return;
            _list.Clear();

            var quests = _tracker != null ? _tracker.VisibleQuests : new List<QuestProgress>();
            if (_showWeekly || quests.Count == 0)
            {
                var empty = Text(_showWeekly ? noWeeklyText : noTasksText, 28, TealText);
                empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                empty.style.marginTop = 40;
                _list.Add(empty);
            }
            else
            {
                for (int i = 0; i < quests.Count; i++) _list.Add(TaskRow(i + 1, quests[i]));
            }

            int claimable = _tracker != null && !_showWeekly ? _tracker.ClaimableCount : 0;
            _claimAll.SetEnabled(claimable > 0);
            _claimAll.style.opacity = claimable > 0 ? 1f : 0.55f;
        }

        UIE.VisualElement TaskRow(int number, QuestProgress q)
        {
            var row = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            row.style.flexDirection = UIE.FlexDirection.Row;
            row.style.alignItems = UIE.Align.FlexEnd;
            row.style.marginBottom = 46;

            var left = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            left.style.flexGrow = 1;
            left.style.flexShrink = 1;
            var label = Text(string.Format(taskLabelFormat, number, QuestTracker.Name(q.Definition)), 28, TealText);
            label.style.whiteSpace = UIE.WhiteSpace.Normal;
            label.style.marginLeft = 10;
            label.style.marginBottom = 8;
            left.Add(label);

            var bar = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            bar.style.height = 46;
            bar.style.backgroundColor = Color.white;
            Border(bar, Teal, 5, 23);
            bar.style.overflow = UIE.Overflow.Hidden;
            bar.style.justifyContent = UIE.Justify.Center;
            var fill = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            fill.style.position = UIE.Position.Absolute;
            fill.style.left = 0; fill.style.top = 0; fill.style.bottom = 0;
            fill.style.width = new UIE.Length(Mathf.Clamp01(q.NormalizedProgress) * 100f, UIE.LengthUnit.Percent);
            fill.style.backgroundColor = Teal;
            bar.Add(fill);
            var count = Text(q.CurrentAmount + " / " + q.TargetAmount, 22, TealText);
            count.style.unityTextAlign = TextAnchor.MiddleCenter;
            bar.Add(count);
            left.Add(bar);
            row.Add(left);

            var apple = Icon(appleIcon, 64, 76);
            apple.style.marginLeft = 40;
            apple.style.marginBottom = -8;
            bool done = q.IsCompleted;
            bool claimed = QuestTracker.IsClaimed(q.Definition);
            apple.style.opacity = done ? (claimed ? 0.45f : 1f) : 0.8f;
            row.Add(apple);
            return row;
        }

        void ClaimAll()
        {
            if (_tracker != null) _tracker.ClaimAll();
            Refill();
        }

        // ---------- small helpers ----------
        static void Fill(UIE.VisualElement e)
        {
            e.style.position = UIE.Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
        }

        static void Border(UIE.VisualElement e, Color c, float w, float r)
        {
            var s = e.style;
            s.borderTopWidth = w; s.borderBottomWidth = w; s.borderLeftWidth = w; s.borderRightWidth = w;
            s.borderTopColor = c; s.borderBottomColor = c; s.borderLeftColor = c; s.borderRightColor = c;
            s.borderTopLeftRadius = r; s.borderTopRightRadius = r; s.borderBottomLeftRadius = r; s.borderBottomRightRadius = r;
        }

        static UIE.Label Text(string text, float size, Color color)
        {
            var l = new UIE.Label(text) { pickingMode = UIE.PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            return l;
        }

        static UIE.VisualElement Icon(Sprite sprite, float w, float h)
        {
            var e = new UIE.VisualElement { pickingMode = UIE.PickingMode.Ignore };
            e.style.width = w; e.style.height = h;
            e.style.flexShrink = 0;
            if (sprite != null)
            {
                e.style.backgroundImage = new UIE.StyleBackground(sprite);
                e.style.backgroundSize = new UIE.BackgroundSize(UIE.BackgroundSizeType.Contain);
            }
            return e;
        }

        static UIE.Button PillButton(System.Action onClick, Color fill, float w, float h)
        {
            var b = new UIE.Button(onClick) { text = "" };
            var s = b.style;
            s.width = w; s.height = h;
            s.flexDirection = UIE.FlexDirection.Row;
            s.alignItems = UIE.Align.Center;
            s.justifyContent = UIE.Justify.Center;
            s.backgroundColor = fill;
            s.marginLeft = 0; s.marginRight = 0; s.marginTop = 0; s.marginBottom = 0;
            s.paddingLeft = 0; s.paddingRight = 0;
            Border(b, fill, 0, h / 2f);
            return b;
        }

        static UIE.Button TabButton(string text, System.Action onClick)
        {
            var b = new UIE.Button(onClick) { text = "" };
            b.style.position = UIE.Position.Absolute;
            b.style.marginLeft = 0; b.style.marginRight = 0; b.style.marginTop = 0; b.style.marginBottom = 0;
            b.style.alignItems = UIE.Align.Center;
            b.style.justifyContent = UIE.Justify.FlexStart;
            b.style.paddingTop = 22;
            b.style.borderTopLeftRadius = 34; b.style.borderTopRightRadius = 34;
            b.style.borderBottomLeftRadius = 0; b.style.borderBottomRightRadius = 0;
            b.style.borderTopWidth = 0; b.style.borderBottomWidth = 0; b.style.borderLeftWidth = 0; b.style.borderRightWidth = 0;
            b.Add(Text(text, 48, Color.white));
            return b;
        }

        static void StyleTab(UIE.Button tab, bool active)
        {
            tab.style.backgroundColor = active ? TabActive : TabInactive;
            var label = UIE.UQueryExtensions.Q<UIE.Label>(tab);
            if (label != null) label.style.color = active ? Color.white : TabInactiveText;
            // the active tab reaches down into the card so they look joined
            tab.style.borderBottomLeftRadius = 0;
            tab.style.borderBottomRightRadius = 0;
        }
    }
}
