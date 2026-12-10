using System.Collections.Generic;
using Luma.AvatarCustomization;
using UnityEngine;

namespace Luma.Progression
{
    /// Something that can be bought in the shop: a character option (clothes, hair, ...),
    /// a piece of furniture, or a wallpaper/floor. Fill in exactly ONE of the three targets.
    /// Everything that is NOT in the shop stays free and visible like before.
    [CreateAssetMenu(menuName = "Luma/Progression/Shop Item", fileName = "ShopItem")]
    public class ShopItem : ScriptableObject
    {
        [Tooltip("Save id. Leave empty to use the asset's name. Don't change it after release (owned items are stored by id).")]
        [SerializeField] string id;
        public string displayName;
        [Tooltip("Picture in the shop. Empty = the furniture/wallpaper icon or the character option's preview.")]
        public Sprite icon;
        [Min(0)] public int price = 50;
        [Min(1)] public int requiredLevel = 1;

        [Header("What it unlocks (fill in one)")]
        public AvatarOption avatarOption;
        public FurnitureData furniture;
        public SurfaceData surface;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string DisplayName => !string.IsNullOrEmpty(displayName) ? displayName
            : avatarOption != null ? avatarOption.DisplayName
            : furniture != null ? furniture.displayName
            : surface != null ? surface.displayName : name;

        public UnityEngine.Object Target => avatarOption != null ? avatarOption
            : furniture != null ? furniture
            : surface != null ? (UnityEngine.Object)surface : null;

        public bool IsCharacterItem => avatarOption != null;
        public string CategoryLabel => IsCharacterItem ? "Karakter" : "Huis";

        public Sprite IconSprite => icon != null ? icon
            : furniture != null ? furniture.icon
            : surface != null ? surface.icon : null;
        public Texture2D IconTexture => icon == null && avatarOption != null ? avatarOption.Preview : null;
    }
}
