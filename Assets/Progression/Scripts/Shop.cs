using System;
using System.Collections.Generic;
using Luma.AvatarCustomization;
using UnityEngine;

namespace Luma.Progression
{
    public enum BuyResult { Ok, AlreadyOwned, LevelTooLow, NotEnoughGold, Invalid }

    /// Buying and owning shop items. Owned items are saved on the device.
    /// Other systems ask Shop.IsLocked(thing) to hide things that still have to be bought.
    public static class Shop
    {
        const string OwnedKey = "luma_shop_owned";

        static ShopCatalog catalog;
        static readonly HashSet<string> owned = new();
        static bool loaded;

        public static event Action<ShopItem> Purchased;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            catalog = null;
            owned.Clear();
            loaded = false;
            Purchased = null;
        }

        /// The catalog named "ShopCatalog" in a Resources folder.
        public static ShopCatalog Catalog
        {
            get
            {
                if (catalog == null) catalog = Resources.Load<ShopCatalog>("ShopCatalog");
                return catalog;
            }
        }

        public static IReadOnlyList<ShopItem> Items =>
            Catalog != null ? (IReadOnlyList<ShopItem>)Catalog.items : Array.Empty<ShopItem>();

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            owned.Clear();
            foreach (var id in PlayerPrefs.GetString(OwnedKey, "").Split(';'))
                if (!string.IsNullOrEmpty(id)) owned.Add(id);
        }

        static void Save()
        {
            PlayerPrefs.SetString(OwnedKey, string.Join(";", owned));
            PlayerPrefs.Save();
        }

        public static bool IsOwned(ShopItem item)
        {
            if (item == null) return false;
            Load();
            return owned.Contains(item.Id);
        }

        /// True when this character option / furniture / wallpaper is sold in the shop and not bought yet.
        public static bool IsLocked(UnityEngine.Object thing)
        {
            if (thing == null || Catalog == null) return false;
            foreach (var item in Catalog.items)
                if (item != null && item.Target == thing && !IsOwned(item)) return true;
            return false;
        }

        public static BuyResult Check(ShopItem item)
        {
            if (item == null || item.Target == null) return BuyResult.Invalid;
            if (IsOwned(item)) return BuyResult.AlreadyOwned;
            if (PlayerProgress.Level < item.requiredLevel) return BuyResult.LevelTooLow;
            if (!PlayerProgress.CanAfford(item.price)) return BuyResult.NotEnoughGold;
            return BuyResult.Ok;
        }

        public static BuyResult Buy(ShopItem item)
        {
            var result = Check(item);
            if (result != BuyResult.Ok) return result;
            if (!PlayerProgress.TrySpendGold(item.price)) return BuyResult.NotEnoughGold;
            Load();
            owned.Add(item.Id);
            Save();
            Purchased?.Invoke(item);
            return BuyResult.Ok;
        }

        /// Forget everything that was bought (for testing).
        public static void ResetOwned()
        {
            owned.Clear();
            loaded = true;
            PlayerPrefs.DeleteKey(OwnedKey);
            PlayerPrefs.Save();
        }
    }
}
