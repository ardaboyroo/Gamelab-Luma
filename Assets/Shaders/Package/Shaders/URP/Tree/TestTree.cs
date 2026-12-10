using System.Collections.Generic;
using UnityEngine;

//Made with the use of CLAUDE

public class SeeThroughFade : MonoBehaviour
{
    public Transform player;
    public Camera cam;

    public LayerMask occluderLayers = ~0;
    public float heightOffset = 1.0f;
    public float radius = 0.4f;

    [Range(0f, 1f)] public float fadeAmount = 0.3f;
    public float fadeSpeed = 4f;

    static readonly int FadeID = Shader.PropertyToID("_Fade");

    // Fade Property
    readonly Dictionary<Renderer, float> current = new Dictionary<Renderer, float>();

    readonly HashSet<Renderer> blocking = new HashSet<Renderer>();
    readonly List<Renderer> toRemove = new List<Renderer>();
    MaterialPropertyBlock mpb;

    void Awake()
    {
        mpb = new MaterialPropertyBlock();
    }

    void LateUpdate()
    {
        Camera c = cam != null ? cam : Camera.main;
        if (player == null || c == null) return;

        // Detects between camera and player
        blocking.Clear();
        Vector3 from = c.transform.position;
        Vector3 to = player.position + Vector3.up * heightOffset;
        Vector3 dir = to - from;
        float dist = dir.magnitude;

        if (dist > 0.01f)
        {
            RaycastHit[] hits = Physics.SphereCastAll(
                from, radius, dir / dist, dist - radius, occluderLayers,
                QueryTriggerInteraction.Collide);

            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(player)) continue;

                Renderer[] rends = hit.collider.GetComponentsInChildren<Renderer>();
                if (rends.Length == 0)
                {
                    Renderer parentRend = hit.collider.GetComponentInParent<Renderer>();
                    if (parentRend != null) blocking.Add(parentRend);
                }
                foreach (Renderer r in rends) blocking.Add(r);
            }
        }

        foreach (Renderer r in blocking)
            if (!current.ContainsKey(r)) current[r] = 1f;

        toRemove.Clear();
        List<Renderer> keys = new List<Renderer>(current.Keys);
        foreach (Renderer r in keys)
        {
            if (r == null) { toRemove.Add(r); continue; }

            float target = blocking.Contains(r) ? fadeAmount : 1f;
            float value = Mathf.MoveTowards(current[r], target, fadeSpeed * Time.deltaTime);
            current[r] = value;
            ApplyFade(r, value);

            if (value >= 1f && !blocking.Contains(r)) toRemove.Add(r);
        }

        foreach (Renderer r in toRemove)
        {
            if (r != null) ClearFade(r);
            current.Remove(r);
        }
    }

    void ApplyFade(Renderer r, float value)
    {
        r.GetPropertyBlock(mpb);
        mpb.SetFloat(FadeID, value);
        r.SetPropertyBlock(mpb);
    }

    void ClearFade(Renderer r)
    {
        r.SetPropertyBlock(null);
    }

    void OnDisable()
    {
        foreach (Renderer r in current.Keys)
            if (r != null) ClearFade(r);
        current.Clear();
    }
}
