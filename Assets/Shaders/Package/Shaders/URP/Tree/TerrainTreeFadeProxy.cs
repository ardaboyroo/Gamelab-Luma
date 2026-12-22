using System.Collections.Generic;
using Luma.Environment.Rendering;
using UnityEngine;

/// Temporarily represents eligible terrain trees as pooled, fadeable GameObjects.
/// Tree indices stay stable: only the hidden/restored instance is updated in the runtime copy.
public class TerrainTreeFadeProxy : MonoBehaviour
{
    public Terrain terrain;
    public Transform player;
    public Camera cam;
    public float heightOffset = 1f;
    [Tooltip("Broad-phase padding. A 3D collider-bounds test determines which trees actually need proxies.")]
    public float detectRadius = 4f;
    public float checksPerSecond = 10f;
    public float keepAliveSeconds = 1f;
    [Min(4)] public float cellSize = 32f;
    public bool drawDebug = true;

    TerrainData originalData, runtimeData;
    TreeInstance[] allTrees;
    TreePrototype[] prototypes;
    Bounds[] worldBounds;
    bool[] eligible;
    int[] visited;
    int stamp;
    float nextCheck;
    bool initialized;
    Transform proxyParent;
    SeeThroughFade fade;
    Vector3 lastA, lastB;
    class Proxy { public GameObject go; public Renderer[] renderers; public float lastNeeded; }
    readonly Dictionary<int, Proxy> proxies = new Dictionary<int, Proxy>();
    readonly Dictionary<int, Stack<Proxy>> pools = new Dictionary<int, Stack<Proxy>>();
    readonly Dictionary<Vector2Int, List<int>> cells = new Dictionary<Vector2Int, List<int>>();
    readonly List<int> toRemove = new List<int>();
    readonly List<Material> materialScratch = new List<Material>();

    void OnEnable() { nextCheck = 0; }
    void Start() { TryInitialize(); }
    bool TryInitialize()
    {
        if (initialized) return true;
        if (terrain == null) terrain = GetComponent<Terrain>();
        if (terrain == null || player == null || terrain.terrainData == null) return false;
        Camera camera = cam != null ? cam : Camera.main;
        if (camera != null) fade = camera.GetComponent<SeeThroughFade>();
        int mask = fade != null ? fade.occluderLayers.value : ~0;
        originalData = terrain.terrainData;
        runtimeData = Instantiate(originalData);
        terrain.terrainData = runtimeData;
        var terrainCollider = terrain.GetComponent<TerrainCollider>();
        if (terrainCollider != null) terrainCollider.terrainData = runtimeData;
        allTrees = runtimeData.treeInstances; prototypes = runtimeData.treePrototypes;
        worldBounds = new Bounds[allTrees.Length]; eligible = new bool[allTrees.Length]; visited = new int[allTrees.Length];
        var localBounds = new Bounds[prototypes.Length]; var supported = new bool[prototypes.Length];
        for (int type = 0; type < prototypes.Length; type++)
        {
            var prefab = prototypes[type].prefab;
            if (prefab == null) continue;
            bool canFade = false;
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(false))
            {
                materialScratch.Clear(); renderer.GetSharedMaterials(materialScratch);
                foreach (var material in materialScratch) if (FadeMaterialCache.Supports(material)) { canFade = true; break; }
                if (canFade) break;
            }
            if (!canFade) continue;
            bool found = false;
            foreach (var collider in prefab.GetComponentsInChildren<Collider>(false))
            {
                if (!collider.enabled || ((1 << collider.gameObject.layer) & mask) == 0) continue;
                Bounds local;
                if (collider is BoxCollider box) local = new Bounds(box.center, Abs(box.size));
                else if (collider is MeshCollider mesh && mesh.sharedMesh != null) local = mesh.sharedMesh.bounds;
                else if (collider is SphereCollider sphere) local = new Bounds(sphere.center, Vector3.one * sphere.radius * 2);
                else if (collider is CapsuleCollider capsule)
                {
                    var size = Vector3.one * capsule.radius * 2; size[capsule.direction] = Mathf.Max(capsule.height, size[capsule.direction]);
                    local = new Bounds(capsule.center, size);
                }
                else continue;
                var bounds = TransformBounds(local, prefab.transform.worldToLocalMatrix * collider.transform.localToWorldMatrix);
                if (!found) { localBounds[type] = bounds; found = true; } else localBounds[type].Encapsulate(bounds);
            }
            supported[type] = found;
            if (found) pools[type] = new Stack<Proxy>();
        }
        for (int i = 0; i < allTrees.Length; i++)
        {
            var instance = allTrees[i];
            if (!supported[instance.prototypeIndex]) continue;
            eligible[i] = true;
            var prefab = prototypes[instance.prototypeIndex].prefab;
            var scale = Vector3.Scale(prefab.transform.localScale, new Vector3(instance.widthScale, instance.heightScale, instance.widthScale));
            var matrix = Matrix4x4.TRS(WorldPosition(instance), Quaternion.Euler(0, instance.rotation * Mathf.Rad2Deg, 0), scale);
            var bounds = TransformBounds(localBounds[instance.prototypeIndex], matrix); worldBounds[i] = bounds;
            var min = Cell(bounds.min); var max = Cell(bounds.max);
            for (int z = min.y; z <= max.y; z++) for (int x = min.x; x <= max.x; x++)
            {
                var key = new Vector2Int(x, z);
                if (!cells.TryGetValue(key, out var list)) { list = new List<int>(); cells.Add(key, list); }
                list.Add(i);
            }
        }
        proxyParent = new GameObject("TerrainTreeFadeProxies").transform;
        initialized = true; return true;
    }

    void Update()
    {
        if (!initialized && !TryInitialize()) return;
        if (Time.time < nextCheck || player == null) return;
        nextCheck = Time.time + 1f / Mathf.Max(1f, checksPerSecond);
        Camera camera = cam != null ? cam : Camera.main;
        if (camera == null) return;
        Vector3 a = camera.transform.position, b = player.position + Vector3.up * (fade != null ? fade.heightOffset : heightOffset);
        lastA = a; lastB = b;
        Vector3 direction = b - a; float distance = direction.magnitude;
        if (distance < .01f) return;
        float radius = fade != null ? Mathf.Max(0, fade.radius) : Mathf.Max(0, detectRadius);
        float padding = Mathf.Max(radius, detectRadius);
        Vector3 margin = new Vector3(padding, 0, padding);
        var min = Cell(Vector3.Min(a, b) - margin); var max = Cell(Vector3.Max(a, b) + margin);
        var ray = new Ray(a, direction / distance);
        if (++stamp == 0) { System.Array.Clear(visited, 0, visited.Length); stamp = 1; }
        for (int z = min.y; z <= max.y; z++) for (int x = min.x; x <= max.x; x++)
        {
            if (!cells.TryGetValue(new Vector2Int(x, z), out var candidates)) continue;
            foreach (int i in candidates)
            {
                if (visited[i] == stamp) continue;
                visited[i] = stamp;
                var bounds = worldBounds[i]; bounds.Expand(radius * 2);
                if (!bounds.IntersectRay(ray, out float hitDistance) || hitDistance > distance) continue;
                if (proxies.TryGetValue(i, out var proxy)) proxy.lastNeeded = Time.time;
                else
                {
                    proxy = Rent(i); proxy.lastNeeded = Time.time;
                    var hidden = allTrees[i]; hidden.widthScale = 0; hidden.heightScale = 0;
                    runtimeData.SetTreeInstance(i, hidden);
                    proxy.go.SetActive(true); proxies.Add(i, proxy);
                }
            }
        }
        float retention = Mathf.Max(keepAliveSeconds, fade != null && fade.fadeSpeed > 0
            ? (1 - Mathf.Clamp01(fade.fadeAmount)) / fade.fadeSpeed + 1f / Mathf.Max(1, checksPerSecond) : 1f);
        toRemove.Clear();
        foreach (var pair in proxies) if (Time.time - pair.Value.lastNeeded > retention) toRemove.Add(pair.Key);
        foreach (int index in toRemove)
        {
            var proxy = proxies[index];
            if (fade != null) fade.ForgetRenderers(proxy.renderers);
            proxy.go.SetActive(false);
            runtimeData.SetTreeInstance(index, allTrees[index]);
            pools[allTrees[index].prototypeIndex].Push(proxy); proxies.Remove(index);
        }
    }

    Proxy Rent(int index)
    {
        var instance = allTrees[index]; var prefab = prototypes[instance.prototypeIndex].prefab;
        var pool = pools[instance.prototypeIndex];
        Proxy proxy;
        if (pool.Count > 0) proxy = pool.Pop();
        else
        {
            var go = Instantiate(prefab, proxyParent); go.SetActive(false);
            proxy = new Proxy { go = go, renderers = go.GetComponentsInChildren<Renderer>(true) };
        }
        proxy.go.transform.SetPositionAndRotation(WorldPosition(instance), Quaternion.Euler(0, instance.rotation * Mathf.Rad2Deg, 0));
        proxy.go.transform.localScale = Vector3.Scale(prefab.transform.localScale, new Vector3(instance.widthScale, instance.heightScale, instance.widthScale));
        return proxy;
    }
    Vector3 WorldPosition(TreeInstance instance) => Vector3.Scale(instance.position, runtimeData.size) + terrain.transform.position;
    Vector2Int Cell(Vector3 position) => new Vector2Int(Mathf.FloorToInt(position.x / Mathf.Max(4, cellSize)), Mathf.FloorToInt(position.z / Mathf.Max(4, cellSize)));
    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
    {
        Vector3 e = bounds.extents;
        return new Bounds(matrix.MultiplyPoint3x4(bounds.center),
            (Abs(matrix.MultiplyVector(new Vector3(e.x, 0, 0))) + Abs(matrix.MultiplyVector(new Vector3(0, e.y, 0))) + Abs(matrix.MultiplyVector(new Vector3(0, 0, e.z)))) * 2);
    }
    void OnDrawGizmos()
    {
        if (!drawDebug || !Application.isPlaying || !initialized) return;
        Gizmos.color = Color.yellow; Gizmos.DrawLine(lastA, lastB);
        foreach (var pair in proxies) { Gizmos.color = Color.green; Gizmos.DrawWireSphere(pair.Value.go.transform.position, 1); }
    }
    void OnDisable()
    {
        foreach (var proxy in proxies.Values) if (fade != null) fade.ForgetRenderers(proxy.renderers);
        proxies.Clear(); pools.Clear(); cells.Clear(); toRemove.Clear();
        if (terrain != null && originalData != null)
        {
            terrain.terrainData = originalData;
            var collider = terrain.GetComponent<TerrainCollider>(); if (collider != null) collider.terrainData = originalData;
        }
        if (proxyParent != null) Destroy(proxyParent.gameObject);
        if (runtimeData != null) Destroy(runtimeData);
        initialized = false; originalData = null; runtimeData = null; proxyParent = null;
        allTrees = null; prototypes = null; worldBounds = null; eligible = null; visited = null;
    }
}
