using UnityEngine;

namespace Luma.Environment.Rendering
{
    [CreateAssetMenu(menuName = "Luma/Rendering/Fade Shader Variants")]
    public sealed class FadeShaderVariants : ScriptableObject
    {
        public const string ResourcePath = "Rendering/SeeThroughFadeVariants";
        public Shader opaqueShader;
        public Shader fadeShader;
        public Shader GetFadeShader(Shader source) => source == opaqueShader && fadeShader != null ? fadeShader : source;
    }
}
