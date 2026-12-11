using System;
using System.Collections.Generic;
using Luma.Interaction;
using Luma.Taskboard;
using UnityEngine;

namespace Luma.Progression
{
    /// Runs the tasks from the Taskboard QuestCatalog:
    /// - picking up items counts towards tasks (see Item Objectives),
    /// - a finished task pays its gold + XP reward once and shows a message,
    /// - progress is saved on the device.
    /// Put ONE in each scene where tasks can progress (e.g. the world scene).
    public class QuestTracker : MonoBehaviour
    {
        public static QuestTracker Instance { get; private set; }

        [Tooltip("The Taskboard catalog with all tasks.")]
        public QuestCatalog catalog;

        [Serializable]
        public class ItemObjective
        {
            public QuestDefinition quest;
            [Tooltip("Picking up this item (Item Id on the ItemPickup) adds progress to the task.")]
            public string itemId = "apple";
        }

        [Tooltip("Which pickups count for which task.")]
        public List<ItemObjective> itemObjectives = new();

        [Header("Messages")]
        public string completedFormat = "Taak voltooid: {0}!";
        public string rewardFormat = "+{0} goud   +{1} XP";
        public string levelUpFormat = "Level {0}!";

        const string KeyPrefix = "luma_quest_";

        public QuestLog Log { get; private set; }

        /// Something about the tasks changed (progress or completion). For UI.
        public event Action Changed;

        void Awake()
        {
            Instance = this;
            if (catalog == null) { Debug.LogWarning("[QuestTracker] No QuestCatalog assigned.", this); return; }

            Log = catalog.CreateLog();
            // load saved progress BEFORE listening, so loading a finished task doesn't pay again
            foreach (var p in Log.Quests)
            {
                int saved = PlayerPrefs.GetInt(Key(p.Definition), 0);
                if (saved > 0) Log.SetProgress(p.Definition, saved);
                // tasks finished before claiming existed were already paid
                if (p.IsCompleted && autoClaimRewards) SetClaimed(p.Definition);
            }
            Log.ProgressChanged += OnProgressChanged;
            Log.QuestCompleted += OnQuestCompleted;
        }

        void OnEnable()
        {
            PlayerInventory.Changed += OnItemAdded;
            PlayerProgress.LeveledUp += OnLeveledUp;
        }

        void OnDisable()
        {
            PlayerInventory.Changed -= OnItemAdded;
            PlayerProgress.LeveledUp -= OnLeveledUp;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Log != null)
            {
                Log.ProgressChanged -= OnProgressChanged;
                Log.QuestCompleted -= OnQuestCompleted;
            }
        }

        static string Key(QuestDefinition q) => KeyPrefix + q.name;

        void OnItemAdded(string itemId, int added, int total)
        {
            if (Log == null || added <= 0) return;
            foreach (var o in itemObjectives)
                if (o != null && o.quest != null && o.itemId == itemId)
                    Log.AddProgress(o.quest, added);
        }

        void OnProgressChanged(QuestProgress p)
        {
            PlayerPrefs.SetInt(Key(p.Definition), p.CurrentAmount);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        void OnQuestCompleted(QuestProgress p)
        {
            PickupPopup.Instance?.ShowMessage(string.Format(completedFormat, Name(p.Definition)));
            if (autoClaimRewards) Claim(p);
            Changed?.Invoke();
        }

        // ---------- claiming rewards ----------
        [Tooltip("On: a finished task pays its reward straight away. Off: the reward waits until it is claimed (e.g. 'Claim all' on the taskboard).")]
        public bool autoClaimRewards = true;

        const string ClaimedPrefix = "luma_quest_claimed_";
        static string ClaimedKey(QuestDefinition q) => ClaimedPrefix + q.name;
        static void SetClaimed(QuestDefinition q) { PlayerPrefs.SetInt(ClaimedKey(q), 1); PlayerPrefs.Save(); }

        public static bool IsClaimed(QuestDefinition q) => q != null && PlayerPrefs.GetInt(ClaimedKey(q), 0) == 1;
        public static bool CanClaim(QuestProgress p) => p != null && p.IsCompleted && !IsClaimed(p.Definition);

        /// Pays the reward of a finished task once. Returns false if there was nothing to claim.
        public bool Claim(QuestProgress p)
        {
            if (!CanClaim(p)) return false;
            var q = p.Definition;
            SetClaimed(q);
            if (q.Rewards.Gold > 0 || q.Rewards.XP > 0)
                PickupPopup.Instance?.ShowMessage(string.Format(rewardFormat, q.Rewards.Gold, q.Rewards.XP));
            PlayerProgress.AddGold(q.Rewards.Gold);
            PlayerProgress.AddXp(q.Rewards.XP);
            Changed?.Invoke();
            return true;
        }

        /// Claims every finished, unclaimed task. Returns how many were claimed.
        public int ClaimAll()
        {
            int n = 0;
            if (Log == null) return 0;
            foreach (var p in Log.Quests) if (Claim(p)) n++;
            return n;
        }

        public int ClaimableCount
        {
            get
            {
                int n = 0;
                if (Log != null) foreach (var p in Log.Quests) if (CanClaim(p)) n++;
                return n;
            }
        }

        /// The tasks to show in lists (the taskboard). Same filter as the HUD.
        public System.Collections.Generic.List<QuestProgress> VisibleQuests
        {
            get
            {
                var list = new System.Collections.Generic.List<QuestProgress>();
                if (Log == null) return list;
                foreach (var p in Log.Quests)
                    if (!onlyTasksWithObjectives || HasObjective(p.Definition)) list.Add(p);
                return list;
            }
        }

        void OnLeveledUp(int level)
        {
            PickupPopup.Instance?.ShowMessage(string.Format(levelUpFormat, level));
        }

        public static string Name(QuestDefinition q) =>
            q == null ? "" : string.IsNullOrEmpty(q.QuestName) ? q.name : q.QuestName;

        [Tooltip("Only show tasks that have an Item Objective here (others in the catalog are ignored for now).")]
        public bool onlyTasksWithObjectives = true;

        /// The first unfinished task (what the HUD shows), or null when everything is done.
        public QuestProgress CurrentQuest
        {
            get
            {
                if (Log == null) return null;
                // prefer tasks that can actually progress in this scene
                foreach (var p in Log.Quests)
                    if (!p.IsCompleted && HasObjective(p.Definition)) return p;
                if (onlyTasksWithObjectives) return null;
                foreach (var p in Log.Quests)
                    if (!p.IsCompleted) return p;
                return null;
            }
        }

        bool HasObjective(QuestDefinition q)
        {
            foreach (var o in itemObjectives) if (o != null && o.quest == q) return true;
            return false;
        }

        /// Rebuild the live log without firing completion events or paying rewards.
        public void ResetRuntimeProgress()
        {
            if (Log != null)
            {
                Log.ProgressChanged -= OnProgressChanged;
                Log.QuestCompleted -= OnQuestCompleted;
            }
            Log = catalog != null ? catalog.CreateLog() : null;
            if (Log != null)
            {
                Log.ProgressChanged += OnProgressChanged;
                Log.QuestCompleted += OnQuestCompleted;
            }
            Changed?.Invoke();
        }

        /// Forget all task progress (for testing). Takes effect the next time a scene loads.
        public static void ResetSavedProgress(QuestCatalog fromCatalog)
        {
            if (fromCatalog == null) return;
            foreach (var q in fromCatalog.Quests)
                if (q != null) { PlayerPrefs.DeleteKey(Key(q)); PlayerPrefs.DeleteKey(ClaimedKey(q)); }
            PlayerPrefs.Save();
        }
    }
}
