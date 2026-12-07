using System;
using UnityEngine;

namespace Luma.Progression
{
    /// The player's gold, XP and level. Saved on the device (PlayerPrefs).
    /// Numbers for the levels come from the ProgressionSettings asset in a Resources folder.
    public static class PlayerProgress
    {
        const string GoldKey = "luma_gold";
        const string XpKey = "luma_xp";
        const string StartedKey = "luma_progress_started";

        static ProgressionSettings settings;
        static bool loaded;
        static int gold, xp;

        public static event Action<int> GoldChanged;        // new amount
        public static event Action<int, int> XpChanged;     // added, new total
        public static event Action<int> LeveledUp;          // new level

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            loaded = false;
            settings = null;
            GoldChanged = null;
            XpChanged = null;
            LeveledUp = null;
        }

        public static ProgressionSettings Settings
        {
            get
            {
                if (settings == null) settings = Resources.Load<ProgressionSettings>("ProgressionSettings");
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<ProgressionSettings>();
                    Debug.LogWarning("[PlayerProgress] No ProgressionSettings in a Resources folder, using defaults.");
                }
                return settings;
            }
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            if (PlayerPrefs.GetInt(StartedKey, 0) == 0)
            {
                PlayerPrefs.SetInt(StartedKey, 1);
                PlayerPrefs.SetInt(GoldKey, Settings.startingGold);
                PlayerPrefs.Save();
            }
            gold = Mathf.Max(0, PlayerPrefs.GetInt(GoldKey, 0));
            xp = Mathf.Max(0, PlayerPrefs.GetInt(XpKey, 0));
        }

        static void Save()
        {
            PlayerPrefs.SetInt(GoldKey, gold);
            PlayerPrefs.SetInt(XpKey, xp);
            PlayerPrefs.Save();
        }

        // ---------- gold ----------
        public static int Gold { get { Load(); return gold; } }

        public static void AddGold(int amount)
        {
            if (amount <= 0) return;
            Load();
            gold += amount;
            Save();
            GoldChanged?.Invoke(gold);
        }

        public static bool CanAfford(int price) => Gold >= price;

        public static bool TrySpendGold(int price)
        {
            Load();
            if (price < 0 || gold < price) return false;
            gold -= price;
            Save();
            GoldChanged?.Invoke(gold);
            return true;
        }

        // ---------- XP / level ----------
        public static int TotalXp { get { Load(); return xp; } }
        public static int Level => Settings.LevelForTotalXp(TotalXp);
        public static int MaxLevel => Settings.maxLevel;
        public static bool IsMaxLevel => Level >= MaxLevel;

        /// XP earned inside the current level, and how much this level needs in total.
        public static int XpIntoLevel => IsMaxLevel ? 0 : TotalXp - Settings.TotalXpForLevel(Level);
        public static int XpForThisLevel => Settings.XpToNextLevel(Level);

        public static void AddXp(int amount)
        {
            if (amount <= 0) return;
            Load();
            int before = Level;
            int cap = Settings.TotalXpForLevel(MaxLevel);
            xp = Mathf.Min(xp + amount, cap);   // no XP past the max level
            Save();
            XpChanged?.Invoke(amount, xp);
            int after = Level;
            for (int l = before + 1; l <= after; l++) LeveledUp?.Invoke(l);
        }

        /// Puts gold and XP back to the start (for testing).
        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(GoldKey);
            PlayerPrefs.DeleteKey(XpKey);
            PlayerPrefs.DeleteKey(StartedKey);
            PlayerPrefs.Save();
            loaded = false;
            Load();
            GoldChanged?.Invoke(gold);
            XpChanged?.Invoke(0, xp);
        }
    }
}
