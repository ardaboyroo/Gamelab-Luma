using UnityEngine;

namespace Luma.AvatarCustomization
{
    [CreateAssetMenu(menuName = "Luma/Avatar/Options/Hat")]
    public sealed class HatOption : AvatarPrefabOption
    {
        [SerializeField] private bool allowsHair;
        public bool AllowsHair => allowsHair;
        public override AvatarCategory Category => AvatarCategory.Hats;
    }
}
