using System;
using System.Collections.Generic;
using UnityEngine;

namespace Luma.Environment.Rendering
{
    /// Shared materials at the shader's sixteen dither steps avoid per-renderer property blocks.
    public sealed class FadeMaterialCache : IDisposable
    {
        public const int Steps = 16;
        // Shader Graph's Bayer thresholds are 1/17 ... 16/17. Match its
        // coverage exactly, and use the middle of each interval to avoid ties.
        public static int Quantize(float value) => Mathf.Clamp(Mathf.FloorToInt(value * 17f), 0, Steps);
        static readonly int FadeId = Shader.PropertyToID("_Fade");
        readonly Dictionary<Material, Material[]> materials = new Dictionary<Material, Material[]>();
        readonly FadeShaderVariants shaders;
        public FadeMaterialCache(FadeShaderVariants shaders) { this.shaders = shaders; }
        public static bool Supports(Material material) => material != null && material.HasProperty(FadeId);
        public Material Get(Material source, int step)
        {
            if (step == Steps || !Supports(source)) return source;
            if (!materials.TryGetValue(source, out var variants))
            {
                variants = new Material[Steps]; materials.Add(source, variants);
            }
            if (variants[step] == null)
            {
                var shader = shaders != null ? shaders.GetFadeShader(source.shader) : source.shader;
                // Construct with the target shader: some Shader Graph materials retain the
                // source shader when changing it after copying the material.
                var variant = new Material(shader) { name = source.name + " [Fade " + step + "]", hideFlags = HideFlags.HideAndDontSave };
                variant.CopyPropertiesFromMaterial(source);
                if (shader != source.shader) variant.renderQueue = -1;
                variant.SetFloat(FadeId, step == 0 ? 0f : (step + .5f) / 17f); variants[step] = variant;
            }
            return variants[step];
        }
        public void Dispose()
        {
            foreach (var variants in materials.Values)
                foreach (var material in variants)
                    if (material != null) UnityEngine.Object.Destroy(material);
            materials.Clear();
        }
    }
}
