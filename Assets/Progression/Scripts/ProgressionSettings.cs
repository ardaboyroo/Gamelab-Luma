using UnityEngine;

namespace Luma.Progression
{
    /// All numbers for levels and XP in one place, so they can be tuned later without touching code.
    /// The game loads the asset named "ProgressionSettings" from a Resources folder.
    [CreateAssetMenu(menuName = "Luma/Progression/Progression Settings", fileName = "ProgressionSettings")]
    public class ProgressionSettings : ScriptableObject
    {
        [Header("Levels")]
        [Min(1)] public int maxLevel = 20;

        [Tooltip("XP needed to go from level 1 to level 2.")]
        [Min(1)] public int xpForLevel2 = 100;

        [Tooltip("Each next level needs this much more XP than the one before (1.2 = 20% more).")]
        [Min(1f)] public float xpGrowth = 1.2f;

        [Tooltip("Optional: exact XP needed for each level-up, starting at 1->2. " +
                 "Leave empty to use the formula above. Missing entries also fall back to the formula.")]
        public int[] customXpPerLevel = new int[0];

        [Header("Start")]
        [Min(0)] public int startingGold = 0;

        [Header("Info (read only)")]
        [SerializeField] int totalXpToMaxLevel;

        /// XP needed to go from this level to the next one (0 at max level).
        public int XpToNextLevel(int level)
        {
            if (level >= maxLevel) return 0;
            int index = level - 1;
            if (customXpPerLevel != null && index >= 0 && index < customXpPerLevel.Length && customXpPerLevel[index] > 0)
                return customXpPerLevel[index];
            return Mathf.Max(1, Mathf.RoundToInt(xpForLevel2 * Mathf.Pow(xpGrowth, level - 1)));
        }

        /// Total XP needed to reach this level from zero.
        public int TotalXpForLevel(int level)
        {
            int total = 0;
            for (int l = 1; l < Mathf.Min(level, maxLevel); l++) total += XpToNextLevel(l);
            return total;
        }

        public int LevelForTotalXp(int totalXp)
        {
            int level = 1;
            int needed = 0;
            while (level < maxLevel)
            {
                needed += XpToNextLevel(level);
                if (totalXp < needed) break;
                level++;
            }
            return level;
        }

        void OnValidate()
        {
            maxLevel = Mathf.Max(1, maxLevel);
            totalXpToMaxLevel = TotalXpForLevel(maxLevel);
        }
    }
}
