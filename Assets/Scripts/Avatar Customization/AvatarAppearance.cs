using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Luma.AvatarCustomization
{
    [RequireComponent(typeof(AvatarRig))]
    public sealed class AvatarAppearance : MonoBehaviour
    {
        [SerializeField] private Shader bodyShader;
        [SerializeField] private Shader tintShader;
        [SerializeField] private GameObject[] legacyParts;
        private AvatarRig rig;
        private Material face, tint;
        private readonly Dictionary<AvatarCategory, AvatarPart> equipped = new();
        private readonly Dictionary<AvatarCategory, RenderTexture> tintedTextures = new();
        private readonly Dictionary<AvatarCategory, string> applied = new();
        public AvatarCustomizationState State { get; private set; }
        public AvatarRig Rig => rig;

        private void Start()
        {
            rig = GetComponent<AvatarRig>();
            face = new Material(rig.BodyRenderer.sharedMaterial) { name = "Avatar face (instance)" };
            if (bodyShader != null) face.shader = bodyShader;
            rig.BodyRenderer.material = face;
            tint = new Material(tintShader);
            foreach (var part in legacyParts) if (part != null) part.SetActive(false);
            var service = AvatarCustomizationService.Instance;
            if (service == null) { Debug.LogError("Avatar customization service is missing.", this); return; }
            State = service.Load();
            foreach (AvatarCategory category in Enum.GetValues(typeof(AvatarCategory))) Apply(category);
        }

        public void Select(AvatarOption option)
        {
            if (option == null || State == null) return;
            var service = AvatarCustomizationService.Instance;
            if (service.Resolve(option.Category, option.Id) != option) return;
            State.Get(option.Category).optionId = option.Id;
            if (option is HairOption hair && !hair.Unequip &&
                service.Resolve(AvatarCategory.Hats, State.Get(AvatarCategory.Hats).optionId) is HatOption hat && !hat.Unequip && !hat.AllowsHair)
            {
                State.Get(AvatarCategory.Hats).optionId = service.Hats.FirstOrDefault(o => o != null && o.Unequip)?.Id;
                Apply(AvatarCategory.Hats);
            }
            if (option is HatOption selectedHat && !selectedHat.Unequip && !selectedHat.AllowsHair)
            {
                service.NormalizeHeadwear(State);
                Apply(AvatarCategory.Hair);
            }
            Apply(option.Category);
            service.Save(State);
        }

        public void SetColor(AvatarCategory category, Color color)
        {
            if (State == null) return;
            State.Get(category).color = new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), 1f);
            Apply(category);
        }

        public void Save() { if (State != null) AvatarCustomizationService.Instance?.Save(State); }
        public void ReloadSavedState()
        {
            if (State == null || AvatarCustomizationService.Instance == null) return;
            State = AvatarCustomizationService.Instance.Load();
            foreach (AvatarCategory category in Enum.GetValues(typeof(AvatarCategory))) Apply(category);
        }
        private void OnApplicationPause(bool paused) { if (paused) Save(); }
        private void OnApplicationQuit() => Save();

        public void Apply(AvatarCategory category)
        {
            var selection = State.Get(category);
            var option = AvatarCustomizationService.Instance.Resolve(category, selection.optionId);
            if (option is AvatarPrefabOption prefab)
            {
                if (!applied.TryGetValue(category, out var oldId) || oldId != prefab.Id)
                {
                    if (equipped.TryGetValue(category, out var old) && old != null) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
                    equipped.Remove(category);
                    if (!prefab.Unequip && prefab.Prefab != null)
                    {
                        var part = Instantiate(prefab.Prefab, rig.PartsParent, false);
                        try { part.Bind(rig); part.gameObject.SetActive(true); equipped[category] = part; }
                        catch (Exception e) { Destroy(part.gameObject); Debug.LogError(e.Message, this); }
                    }
                    applied[category] = prefab.Id;
                }
                if (equipped.TryGetValue(category, out var current) && current != null)
                    foreach (var renderer in current.GetComponentsInChildren<Renderer>(true)) SetRendererColor(renderer, selection.color);
            }
            else if (option is AvatarTextureOption texture)
            {
                if (category == AvatarCategory.Eyes)
                {
                    face.SetTexture("_Eye", texture.Texture);
                    face.SetColor("_EyeColorA", selection.color); face.SetColor("_EyeColorB", selection.color);
                    face.SetColor("_EyeOutlineColor", selection.color);
                }
                if (category == AvatarCategory.Mouth)
                {
                    face.SetTexture("_Mouth", texture.Texture);
                    face.SetColor("_MouthColor", selection.color); face.SetColor("_Lipstick", selection.color);
                }
                if (category == AvatarCategory.Eyebrows)
                {
                    if (!tintedTextures.TryGetValue(category, out var rt))
                    {
                        rt = new RenderTexture(texture.Texture.width, texture.Texture.height, 0) { name = "Avatar eyebrow tint" };
                        rt.Create(); tintedTextures[category] = rt;
                    }
                    tint.SetColor("_Tint", selection.color);
                    Graphics.Blit(texture.Texture, rt, tint);
                    face.SetTexture("_Eyebrows", rt);
                }
            }
            if (category == AvatarCategory.Skin) face.SetColor("_SkinColor", selection.color);
            if (category == AvatarCategory.Hair || category == AvatarCategory.Hats) FitHatAboveHair();
        }

        private void FitHatAboveHair()
        {
            if (!equipped.TryGetValue(AvatarCategory.Hats, out var hat) || hat == null) return;
            var option = AvatarCustomizationService.Instance.Resolve(AvatarCategory.Hats, State.Get(AvatarCategory.Hats).optionId) as HatOption;
            if (option == null || !option.AllowsHair) return;
            hat.transform.localPosition = option.Prefab.transform.localPosition;
            if (!equipped.TryGetValue(AvatarCategory.Hair, out var hair) || hair == null) return;
            var hairTop = HeadHeightRange(hair).y;
            var hatBottom = HeadHeightRange(hat).x;
            // Slightly embed the duck's flat base in the hair so it rests on it.
            hat.transform.localPosition += Vector3.up * Mathf.Max(0, hairTop - hatBottom - 0.03f);
        }

        private Vector2 HeadHeightRange(AvatarPart part)
        {
            var range = new Vector2(float.PositiveInfinity, float.NegativeInfinity);
            foreach (var renderer in part.GetComponentsInChildren<Renderer>())
            {
                Mesh baked = null;
                var mesh = renderer is SkinnedMeshRenderer skin
                    ? (baked = new Mesh()) : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (baked != null) ((SkinnedMeshRenderer)renderer).BakeMesh(baked, true);
                if (mesh == null) continue;
                var bounds = mesh.bounds;
                // Imported rigid meshes need not have Read/Write enabled.
                var vertices = baked != null ? baked.vertices : new Vector3[8];
                if (baked == null)
                    for (int i = 0; i < 8; i++) vertices[i] = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                foreach (var vertex in vertices)
                {
                    float height = rig.RigidAnchor.InverseTransformPoint(renderer.transform.TransformPoint(vertex)).y;
                    range.x = Mathf.Min(range.x, height); range.y = Mathf.Max(range.y, height);
                }
                if (baked != null) Destroy(baked);
            }
            return range;
        }

        private static void SetRendererColor(Renderer renderer, Color color)
        {
            for (int i = 0; i < renderer.sharedMaterials.Length; i++)
            {
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block, i);
                block.SetColor("_BaseColor", color); block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block, i);
            }
        }

        private void OnDestroy()
        {
            if (face != null) Destroy(face);
            if (tint != null) Destroy(tint);
            foreach (var rt in tintedTextures.Values) { rt.Release(); Destroy(rt); }
        }
    }
}
