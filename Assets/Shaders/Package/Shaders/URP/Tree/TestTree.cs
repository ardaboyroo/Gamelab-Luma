using System.Collections.Generic;
using Luma.Environment.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SeeThroughFade : MonoBehaviour
{
    public Transform player;
    public Camera cam;
    public LayerMask occluderLayers = ~0;
    public float heightOffset = 1.0f;
    public float radius = 0.4f;
    [Range(0f, 1f)] public float fadeAmount = 0.3f;
    public float fadeSpeed = 4f;
    public FadeShaderVariants shaderVariants;

    sealed class State
    {
        public Renderer renderer;
        public Material[] original, applied;
        public float value = 1f;
        public int step = FadeMaterialCache.Steps;
        public bool active;
        public int blockedFrame;
    }
    readonly Dictionary<Collider, State[]> colliderCache = new Dictionary<Collider, State[]>();
    readonly Dictionary<Renderer, State> states = new Dictionary<Renderer, State>();
    int frame;
    readonly List<State> active = new List<State>();
    readonly List<Renderer> rendererScratch = new List<Renderer>();
    readonly List<Material> materialScratch = new List<Material>();
    RaycastHit[] hits = new RaycastHit[64];
    FadeMaterialCache materials;

    void OnEnable()
    {
        if (shaderVariants == null) shaderVariants = Resources.Load<FadeShaderVariants>(FadeShaderVariants.ResourcePath);
        materials = new FadeMaterialCache(shaderVariants);
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    void LateUpdate()
    {
        Camera camera = cam != null ? cam : Camera.main;
        if (player == null || camera == null) return;
        frame++;
        Vector3 from = camera.transform.position;
        Vector3 direction = player.position + Vector3.up * heightOffset - from;
        float distance = direction.magnitude;
        if (distance > 0.01f)
        {
            int count;
            // Grow only on saturation; never silently drop blockers in dense houses.
            while (true)
            {
                count = Physics.SphereCastNonAlloc(from, radius, direction / distance, hits,
                    Mathf.Max(0, distance - radius), occluderLayers, QueryTriggerInteraction.Collide);
                if (count < hits.Length) break;
                hits = new RaycastHit[hits.Length * 2];
            }
            for (int i = 0; i < count; i++)
            {
                var collider = hits[i].collider;
                if (collider == null || collider.transform.IsChildOf(player)) continue;
                if (!colliderCache.TryGetValue(collider, out var cached))
                {
                    rendererScratch.Clear(); collider.GetComponentsInChildren(false, rendererScratch);
                    if (rendererScratch.Count == 0)
                    {
                        var parent = collider.GetComponentInParent<Renderer>();
                        if (parent != null) rendererScratch.Add(parent);
                    }
                    for (int j = rendererScratch.Count - 1; j >= 0; j--)
                    {
                        materialScratch.Clear(); rendererScratch[j].GetSharedMaterials(materialScratch);
                        bool supported = false;
                        foreach (var material in materialScratch) if (FadeMaterialCache.Supports(material)) { supported = true; break; }
                        if (!supported) rendererScratch.RemoveAt(j);
                    }
                    cached = new State[rendererScratch.Count];
                    for (int j = 0; j < cached.Length; j++)
                    {
                        var renderer = rendererScratch[j];
                        if (!states.TryGetValue(renderer, out var state)) { state = new State { renderer = renderer }; states.Add(renderer, state); }
                        cached[j] = state;
                    }
                    colliderCache.Add(collider, cached);
                }
                foreach (var state in cached)
                {
                    if (state.blockedFrame == frame || state.renderer == null) continue;
                    state.blockedFrame = frame;
                    Activate(state);
                }
            }
        }
        for (int i = active.Count - 1; i >= 0; i--)
        {
            var state = active[i];
            if (state.renderer == null) { state.active = false; active.RemoveAt(i); continue; }
            bool blocked = state.blockedFrame == frame;
            state.value = Mathf.MoveTowards(state.value, blocked ? fadeAmount : 1f, Mathf.Max(0, fadeSpeed) * Time.deltaTime);
            int step = FadeMaterialCache.Quantize(state.value);
            if (step != state.step)
            {
                for (int j = 0; j < state.original.Length; j++) state.applied[j] = materials.Get(state.original[j], step);
                state.renderer.sharedMaterials = state.applied; state.step = step;
            }
            if (!blocked && state.value >= 1f)
            {
                state.renderer.sharedMaterials = state.original; state.active = false; active.RemoveAt(i);
            }
        }
    }

    void Activate(State state)
    {
        if (state.active) return;
        // Refresh at the start of a fade so runtime room material changes are respected.
        materialScratch.Clear(); state.renderer.GetSharedMaterials(materialScratch);
        if (state.original == null || state.original.Length != materialScratch.Count)
        {
            state.original = new Material[materialScratch.Count]; state.applied = new Material[materialScratch.Count];
        }
        materialScratch.CopyTo(state.original);
        state.value = 1f; state.step = FadeMaterialCache.Steps; state.active = true; active.Add(state);
    }
    // Pool owners restore a tree before hiding it; its next use must start opaque.
    public void ForgetRenderers(Renderer[] renderers)
    {
        foreach (var renderer in renderers)
        {
            if (renderer == null || !states.TryGetValue(renderer, out var state) || !state.active) continue;
            renderer.sharedMaterials = state.original;
            state.value = 1f; state.step = FadeMaterialCache.Steps; state.active = false;
            active.Remove(state);
        }
    }
    public void InvalidateOccluderCache() => colliderCache.Clear();
    void ResetState()
    {
        foreach (var state in active) if (state.renderer != null) state.renderer.sharedMaterials = state.original;
        active.Clear(); states.Clear(); colliderCache.Clear();
        if (materials != null) materials.Dispose(); materials = null;
    }
    void OnSceneUnloaded(Scene scene) { ResetState(); materials = new FadeMaterialCache(shaderVariants); }
    void OnDisable() { SceneManager.sceneUnloaded -= OnSceneUnloaded; ResetState(); }
}
