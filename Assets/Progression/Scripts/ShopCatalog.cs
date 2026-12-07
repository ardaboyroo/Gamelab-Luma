using System.Collections.Generic;
using Luma.AvatarCustomization;
using UnityEngine;

namespace Luma.Progression
{
    [CreateAssetMenu(menuName = "Luma/Progression/Shop Catalog", fileName = "ShopCatalog")]
    public class ShopCatalog : ScriptableObject
    {
        [Tooltip("Shown in this order in the shop.")]
        public List<ShopItem> items = new();
    }
}
