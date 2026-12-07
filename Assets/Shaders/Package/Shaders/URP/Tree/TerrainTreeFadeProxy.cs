using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Laat gepainte terrain-bomen meedoen met SeeThroughFade, zonder de bomen permanent te vervangen.
///
/// Hoe het werkt:
/// - Bomen die (bijna) tussen de camera en de speler staan, worden tijdelijk uit het terrain gehaald
///   en vervangen door een echte instance van hun prefab (met renderer, collider en layer Tree_Occluder).
/// - SeeThroughFade ziet die tijdelijke boom en laat hem wegditheren zoals normaal.
/// - Staat de boom niet meer in de weg, dan wordt de instance opgeruimd en komt de terrain-boom terug.
///
/// Je TerrainData-asset wordt NIET aangepast: het script werkt tijdens Play op een kopie.
///
/// Zet dit script op je Terrain (of een leeg object) en vul de velden in.
/// </summary>
public class TerrainTreeFadeProxy : MonoBehaviour
{
    [Header("Referenties")]
    public Terrain terrain;
    public Transform player;
    [Tooltip("Leeg = Camera.main")]
    public Camera cam;

    [Header("Detectie")]
    [Tooltip("Zelfde waarde als Height Offset in SeeThroughFade.")]
    public float heightOffset = 1f;
    [Tooltip("Hoe ver een boom van de lijn camera-speler mag staan om alvast vervangen te worden (meters). " +
             "Ruim nemen: de kruin is breder dan de stam.")]
    public float detectRadius = 4f;
    [Tooltip("Hoe vaak per seconde er gecontroleerd wordt.")]
    public float checksPerSecond = 10f;
    [Tooltip("Hoe lang een tijdelijke boom blijft staan nadat hij niet meer in de weg staat. " +
             "Moet langer zijn dan de tijd die SeeThroughFade nodig heeft om terug te faden.")]
    public float keepAliveSeconds = 1.0f;

    [Header("Debug")]
    [Tooltip("Lijn camera-speler, detectiezone en vervangen bomen tekenen in de Scene view (en Game view met Gizmos aan).")]
    public bool drawDebug = true;
    Vector3 lastA, lastB;

    TerrainData originalData;
    TerrainData runtimeData;
    TreeInstance[] allTrees;
    Vector3[] worldPos;
    TreePrototype[] prototypes;

    class Proxy { public GameObject go; public float lastNeeded; }
    readonly Dictionary<int, Proxy> proxies = new Dictionary<int, Proxy>();
    readonly List<int> toRemove = new List<int>();
    Transform proxyParent;
    float nextCheck;

    void Start()
    {
        if (terrain == null) terrain = GetComponent<Terrain>();
        if (terrain == null || player == null)
        {
            Debug.LogWarning("TerrainTreeFadeProxy: Terrain of Player ontbreekt.", this);
            enabled = false;
            return;
        }

        // Werk op een kopie, zodat het TerrainData-asset in de editor niet verandert.
        originalData = terrain.terrainData;
        runtimeData = Instantiate(originalData);
        terrain.terrainData = runtimeData;
        var col = terrain.GetComponent<TerrainCollider>();
        if (col != null) col.terrainData = runtimeData;

        allTrees = runtimeData.treeInstances;
        prototypes = runtimeData.treePrototypes;

        Vector3 size = runtimeData.size;
        Vector3 origin = terrain.transform.position;
        worldPos = new Vector3[allTrees.Length];
        for (int i = 0; i < allTrees.Length; i++)
            worldPos[i] = Vector3.Scale(allTrees[i].position, size) + origin;

        // Bewust NIET onder het terrain, anders pakt SeeThroughFade via GetComponentsInChildren alles tegelijk.
        proxyParent = new GameObject("TerrainTreeFadeProxies").transform;
    }

    void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 1f / Mathf.Max(1f, checksPerSecond);

        Camera c = cam != null ? cam : Camera.main;
        if (c == null) return;

        Vector3 a = c.transform.position;
        Vector3 b = player.position + Vector3.up * heightOffset;
        lastA = a; lastB = b;
        Vector2 a2 = new Vector2(a.x, a.z);
        Vector2 b2 = new Vector2(b.x, b.z);
        float r2 = detectRadius * detectRadius;
        bool changed = false;

        // 1. Welke bomen staan nu (bijna) in de weg?
        for (int i = 0; i < worldPos.Length; i++)
        {
            Vector2 p = new Vector2(worldPos[i].x, worldPos[i].z);
            if (DistSqToSegment(p, a2, b2) > r2) continue;

            if (proxies.TryGetValue(i, out Proxy existing))
            {
                existing.lastNeeded = Time.time;
            }
            else
            {
                var go = SpawnProxy(i);
                if (go != null)
                {
                    proxies[i] = new Proxy { go = go, lastNeeded = Time.time };
                    changed = true;
                }
            }
        }

        // 2. Tijdelijke bomen opruimen die al even niet meer in de weg staan.
        toRemove.Clear();
        foreach (var kv in proxies)
            if (Time.time - kv.Value.lastNeeded > keepAliveSeconds) toRemove.Add(kv.Key);
        foreach (int i in toRemove)
        {
            if (proxies[i].go != null) Destroy(proxies[i].go);
            proxies.Remove(i);
            changed = true;
        }

        // 3. Terrain-bomen bijwerken: alles behalve de bomen die nu een tijdelijke instance hebben.
        if (changed) RebuildTerrainTrees();
    }

    GameObject SpawnProxy(int i)
    {
        var inst = allTrees[i];
        var prefab = prototypes[inst.prototypeIndex].prefab;
        if (prefab == null) return null;

        var go = Instantiate(prefab, worldPos[i],
            Quaternion.Euler(0f, inst.rotation * Mathf.Rad2Deg, 0f), proxyParent);
        Vector3 s = prefab.transform.localScale;
        go.transform.localScale = new Vector3(s.x * inst.widthScale, s.y * inst.heightScale, s.z * inst.widthScale);
        return go;
    }

    void RebuildTerrainTrees()
    {
        var list = new List<TreeInstance>(allTrees.Length);
        for (int i = 0; i < allTrees.Length; i++)
            if (!proxies.ContainsKey(i)) list.Add(allTrees[i]);
        runtimeData.SetTreeInstances(list.ToArray(), false);
    }

    static float DistSqToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len = ab.sqrMagnitude;
        float t = len > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
        return (p - (a + ab * t)).sqrMagnitude;
    }

    void OnDrawGizmos()
    {
        if (!drawDebug || !Application.isPlaying || worldPos == null) return;

        // Rood: de lijn van camera naar speler (waar SeeThroughFade langs kijkt)
        Gizmos.color = Color.red;
        Gizmos.DrawLine(lastA, lastB);
        Gizmos.DrawWireSphere(lastB, 0.3f);

        // Geel: detectiezone (detectRadius rond de lijn, op de grond)
        Gizmos.color = Color.yellow;
        Vector3 dir = lastB - lastA; dir.y = 0f;
        Vector3 side = dir.sqrMagnitude > 0f ? Vector3.Cross(Vector3.up, dir.normalized) * detectRadius : Vector3.right * detectRadius;
        Vector3 ga = new Vector3(lastA.x, lastB.y - heightOffset, lastA.z);
        Vector3 gb = new Vector3(lastB.x, lastB.y - heightOffset, lastB.z);
        Gizmos.DrawLine(ga + side, gb + side);
        Gizmos.DrawLine(ga - side, gb - side);
        Gizmos.DrawWireSphere(gb, detectRadius);

        // Groen: bomen die nu tijdelijk een echte prefab zijn
        Gizmos.color = Color.green;
        foreach (var kv in proxies)
        {
            Vector3 p = worldPos[kv.Key];
            Gizmos.DrawLine(p, p + Vector3.up * 15f);
            Gizmos.DrawWireSphere(p, 1f);
        }
    }

    void OnDisable()
    {
        foreach (var kv in proxies)
            if (kv.Value.go != null) Destroy(kv.Value.go);
        proxies.Clear();

        // Origineel TerrainData terugzetten.
        if (terrain != null && originalData != null)
        {
            terrain.terrainData = originalData;
            var col = terrain.GetComponent<TerrainCollider>();
            if (col != null) col.terrainData = originalData;
        }
        if (runtimeData != null) Destroy(runtimeData);
    }
}
