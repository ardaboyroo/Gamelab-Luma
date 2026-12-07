using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Luma.Interaction
{
    /// Very simple item counter: how many of each item the player has picked up.
    /// Saved on the device (PlayerPrefs), so the counts are still there next time you play.
    /// Reset while testing via the menu: Luma > Reset inventory.
    public static class PlayerInventory
    {
        const string SaveKey = "luma_inventory";

        static readonly Dictionary<string, int> counts = new();
        static bool loaded;

        /// itemId, amount added, new total
        public static event Action<string, int, int> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            counts.Clear();
            loaded = false;
            Changed = null;
        }

        public static int Count(string itemId)
        {
            Load();
            return !string.IsNullOrEmpty(itemId) && counts.TryGetValue(itemId, out var n) ? n : 0;
        }

        public static void Add(string itemId, int amount = 1)
        {
            if (string.IsNullOrEmpty(itemId) || amount == 0) return;
            Load();
            int total = Mathf.Max(0, Count(itemId) + amount);
            counts[itemId] = total;
            Save();
            Changed?.Invoke(itemId, amount, total);
        }

        public static IReadOnlyDictionary<string, int> All { get { Load(); return counts; } }

        /// Empties the inventory (also the saved one).
        public static void Clear()
        {
            counts.Clear();
            loaded = true;
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        // saved as "apple=3;pear=1"
        static void Load()
        {
            if (loaded) return;
            loaded = true;
            counts.Clear();
            string data = PlayerPrefs.GetString(SaveKey, "");
            foreach (var entry in data.Split(';'))
            {
                int eq = entry.LastIndexOf('=');
                if (eq <= 0) continue;
                if (int.TryParse(entry.Substring(eq + 1), out int n) && n > 0)
                    counts[entry.Substring(0, eq)] = n;
            }
        }

        static void Save()
        {
            var sb = new StringBuilder();
            foreach (var kv in counts)
            {
                if (kv.Value <= 0) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(kv.Key.Replace(";", "").Replace("=", "")).Append('=').Append(kv.Value);
            }
            PlayerPrefs.SetString(SaveKey, sb.ToString());
            PlayerPrefs.Save();
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Luma/Reset inventory")]
        static void ResetFromMenu()
        {
            Clear();
            Debug.Log("[PlayerInventory] Inventory reset.");
        }
#endif
    }
}
