using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Luma.Environment.EditorTools
{
    /// Generates oak canopy meshes from the original FBX and updates the existing tree prefabs.
    /// The source models, materials, trunk meshes, colliders and placement are preserved.
    public static class OakLodBuilder
    {
        private const string PrefabFolder = "Assets/Resources/Prefabs/New/Env/Trees/";
        private const string SourceModel = "Assets/Resources/Models/New/Environment/01_Trees/Environment_Folliage_OakTrees.fbx";
        private const string MeshFolder = "Assets/Resources/Models/New/Environment/01_Trees/LODs";
        private static readonly string[] Prefabs =
        {
            "PF_Environment_Folliage_OakTree_V1",
            "PF_Environment_Folliage_OakTreeV2",
            "PF_Environment_Folliage_OakTreeMainHub"
        };
        private static readonly string[] Canopies =
        {
            "Oak_Tree_V1_LeaveDeck", "Oak_Tree_V2_LeaveDeck", "OakTree_MainHub_LeaveDeck"
        };

        [MenuItem("Tools/Luma/Environment/Rebuild Oak LODs")]
        private static void RebuildFromMenu() => BuildAll();

        public static string BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Rebuild oak assets outside Play Mode.");
            if (!AssetDatabase.IsValidFolder(MeshFolder))
                AssetDatabase.CreateFolder("Assets/Resources/Models/New/Environment/01_Trees", "LODs");

            var sourceMeshes = AssetDatabase.LoadAllAssetsAtPath(SourceModel).OfType<Mesh>().ToArray();
            var reports = new List<TreeReport>();
            for (int tree = 0; tree < Prefabs.Length; tree++)
            {
                var source = sourceMeshes.Single(m => m.name == Canopies[tree]);
                var data = Read(source);
                var parts = SplitConnectedParts(data);
                var cards = parts.Where(p => p.vertices.Length == 5 && p.indices.Count == 12).ToArray();
                if (cards.Length == 0) throw new InvalidOperationException("No leaf cards found in " + source.name);

                int removedTriangles = CleanCollapsedCardFaces(data, cards);
                var meshes = new Mesh[3];
                var leafCounts = new int[3];
                for (int level = 0; level < 3; level++)
                {
                    float fraction = level == 0 ? 1f : level == 1 ? 0.5f : 0.25f;
                    var selected = SelectCards(cards, data.bounds, fraction);
                    leafCounts[level] = selected.Count;
                    string meshName = Canopies[tree] + "_LOD" + level;
                    var generated = CreateMesh(data, parts, selected, level == 0 ? 1f : level == 1 ? 1.04f : 1.08f, meshName);
                    meshes[level] = SaveMesh(generated, MeshFolder + "/" + meshName + ".asset");
                }

                string path = PrefabFolder + Prefabs[tree] + ".prefab";
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var canopy = prefab.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == Canopies[tree]);
                    var originalRenderer = canopy.GetComponent<MeshRenderer>();
                    var trunks = prefab.GetComponentsInChildren<MeshRenderer>(true)
                        .Where(r => r != originalRenderer && !r.name.StartsWith("Canopy_LOD", StringComparison.Ordinal)).ToArray();
                    canopy.sharedMesh = meshes[0];
                    var middle = SetCanopyLevel(canopy.transform, originalRenderer, meshes[1], "Canopy_LOD1");
                    var distant = SetCanopyLevel(canopy.transform, originalRenderer, meshes[2], "Canopy_LOD2");

                    var group = prefab.GetComponent<LODGroup>();
                    if (group == null) group = prefab.AddComponent<LODGroup>();
                    // Hard transitions avoid rendering both alpha-clipped canopies during a fade.
                    group.fadeMode = LODFadeMode.None;
                    group.animateCrossFading = false;
                    group.SetLODs(new[]
                    {
                        new LOD(0.40f, trunks.Concat(new[] { originalRenderer }).Cast<Renderer>().ToArray()),
                        new LOD(0.16f, trunks.Concat(new[] { middle }).Cast<Renderer>().ToArray()),
                        new LOD(0.025f, trunks.Concat(new[] { distant }).Cast<Renderer>().ToArray())
                    });
                    group.RecalculateBounds();
                    group.enabled = true;
                    PrefabUtility.SaveAsPrefabAsset(prefab, path);
                    int trunkTriangles = trunks.Sum(r => (int)(r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3));
                    reports.Add(new TreeReport
                    {
                        prefab = path,
                        originalCanopyTriangles = data.indices.Length / 3,
                        removedCollapsedTriangles = removedTriangles,
                        originalLeafCards = cards.Length,
                        leafCards = leafCounts,
                        canopyTriangles = meshes.Select(m => (int)(m.GetIndexCount(0) / 3)).ToArray(),
                        treeTriangles = meshes.Select(m => trunkTriangles + (int)(m.GetIndexCount(0) / 3)).ToArray()
                    });
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            AssetDatabase.SaveAssets();
            return JsonUtility.ToJson(new BuildReport { trees = reports.ToArray() }, true);
        }

        private static MeshRenderer SetCanopyLevel(Transform source, MeshRenderer settings, Mesh mesh, string name)
        {
            var child = source.parent.Find(name);
            if (child == null) child = new GameObject(name).transform;
            child.SetParent(source.parent, false);
            child.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            child.localScale = source.localScale;
            var filter = child.GetComponent<MeshFilter>();
            if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = child.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = child.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = settings.sharedMaterials;
            renderer.shadowCastingMode = settings.shadowCastingMode;
            renderer.receiveShadows = settings.receiveShadows;
            renderer.lightProbeUsage = settings.lightProbeUsage;
            renderer.reflectionProbeUsage = settings.reflectionProbeUsage;
            renderer.renderingLayerMask = settings.renderingLayerMask;
            renderer.motionVectorGenerationMode = settings.motionVectorGenerationMode;
            renderer.probeAnchor = settings.probeAnchor;
            return renderer;
        }

        private static Mesh SaveMesh(Mesh generated, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(generated, path); return generated; }
            EditorUtility.CopySerialized(generated, existing);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(generated);
            return existing;
        }

        private static MeshData Read(Mesh mesh)
        {
            // These source meshes have position, normal, tangent and UV0. Fail rather than
            // silently discard any new artist-authored channels after a model re-export.
            var supported = new[] { VertexAttribute.Position, VertexAttribute.Normal, VertexAttribute.Tangent, VertexAttribute.TexCoord0 };
            if (mesh.GetVertexAttributes().Any(a => !supported.Contains(a.attribute)) || mesh.subMeshCount != 1)
                throw new NotSupportedException("Unexpected source mesh channels or submeshes: " + mesh.name);
            using (var snapshot = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                var source = snapshot[0];
                using (var positions = new NativeArray<Vector3>(source.vertexCount, Allocator.Temp))
                using (var normals = new NativeArray<Vector3>(source.vertexCount, Allocator.Temp))
                using (var tangents = new NativeArray<Vector4>(source.vertexCount, Allocator.Temp))
                using (var uvs = new NativeArray<Vector2>(source.vertexCount, Allocator.Temp))
                {
                    source.GetVertices(positions); source.GetNormals(normals); source.GetTangents(tangents); source.GetUVs(0, uvs);
                    var indices = source.indexFormat == IndexFormat.UInt32
                        ? source.GetIndexData<int>().ToArray() : source.GetIndexData<ushort>().Select(x => (int)x).ToArray();
                    return new MeshData { positions = positions.ToArray(), normals = normals.ToArray(), tangents = tangents.ToArray(),
                        uvs = uvs.ToArray(), indices = indices, bounds = mesh.bounds };
                }
            }
        }

        private static List<Part> SplitConnectedParts(MeshData data)
        {
            int[] parents = Enumerable.Range(0, data.positions.Length).ToArray();
            Func<int, int> root = null;
            root = i => parents[i] == i ? i : (parents[i] = root(parents[i]));
            for (int i = 0; i < data.indices.Length; i += 3)
            {
                parents[root(data.indices[i + 1])] = root(data.indices[i]);
                parents[root(data.indices[i + 2])] = root(data.indices[i]);
            }
            var parts = new Dictionary<int, Part>();
            for (int i = 0; i < data.indices.Length; i += 3)
            {
                int key = root(data.indices[i]);
                if (!parts.TryGetValue(key, out var part)) parts[key] = part = new Part { id = key };
                part.indices.AddRange(new[] { data.indices[i], data.indices[i + 1], data.indices[i + 2] });
            }
            foreach (var part in parts.Values)
            {
                part.vertices = part.indices.Distinct().OrderBy(i => i).ToArray();
                part.center = part.vertices.Aggregate(Vector3.zero, (sum, i) => sum + data.positions[i]) / part.vertices.Length;
                part.isCard = part.vertices.Length == 5 && part.indices.Count == 12;
            }
            return parts.Values.OrderBy(p => p.id).ToList();
        }

        private static int CleanCollapsedCardFaces(MeshData data, Part[] cards)
        {
            int removed = 0;
            foreach (var card in cards)
            {
                var areas = Enumerable.Range(0, card.indices.Count / 3).Select(i =>
                    Vector3.Cross(data.positions[card.indices[i * 3 + 1]] - data.positions[card.indices[i * 3]],
                        data.positions[card.indices[i * 3 + 2]] - data.positions[card.indices[i * 3]]).magnitude).ToArray();
                float maximum = areas.Max();
                var kept = new List<int>();
                for (int i = 0; i < areas.Length; i++)
                {
                    // The exported center/diagonal faces have effectively no area. Preserve
                    // all meaningful triangles, their winding, normals, tangents and UVs.
                    if (maximum > 0 && areas[i] < maximum * 0.001f) removed++;
                    else kept.AddRange(card.indices.Skip(i * 3).Take(3));
                }
                if (kept.Count < 6) throw new InvalidOperationException("Leaf cleanup would remove a visible card.");
                card.indices = kept;
            }
            return removed;
        }

        private static HashSet<int> SelectCards(Part[] cards, Bounds bounds, float fraction)
        {
            if (fraction >= 1f) return new HashSet<int>(cards.Select(p => p.id));
            var selected = new HashSet<int>();
            foreach (var cell in cards.GroupBy(p => Cell(p.center, bounds)))
                foreach (var card in cell.OrderBy(p => Hash(p.id)).Take(Mathf.Max(1, Mathf.CeilToInt(cell.Count() * fraction))))
                    selected.Add(card.id);
            // Preserve the outer envelope from 26 directions instead of randomly thinning
            // the silhouette. The retained interior canopy shells also remain intact.
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && y == 0 && z == 0) continue;
                var direction = new Vector3(x, y, z);
                selected.Add(cards.OrderByDescending(p => Vector3.Dot(p.center, direction)).First().id);
            }
            return selected;
        }

        private static int Cell(Vector3 center, Bounds bounds)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(bounds.min.x, bounds.max.x, center.x) * 4), 0, 3);
            int y = Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(bounds.min.y, bounds.max.y, center.y) * 4), 0, 3);
            int z = Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(bounds.min.z, bounds.max.z, center.z) * 4), 0, 3);
            return x + y * 4 + z * 16;
        }

        private static uint Hash(int value)
        {
            unchecked { uint x = (uint)value; x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; return x ^ (x >> 16); }
        }

        private static Mesh CreateMesh(MeshData data, List<Part> parts, HashSet<int> selected, float leafScale, string name)
        {
            var positions = new List<Vector3>(); var normals = new List<Vector3>(); var tangents = new List<Vector4>();
            var uvs = new List<Vector2>(); var indices = new List<int>();
            foreach (var part in parts)
            {
                if (part.isCard && !selected.Contains(part.id)) continue;
                var remap = new Dictionary<int, int>();
                foreach (int oldIndex in part.indices)
                {
                    if (!remap.TryGetValue(oldIndex, out int newIndex))
                    {
                        newIndex = positions.Count; remap.Add(oldIndex, newIndex);
                        var position = part.isCard ? part.center + (data.positions[oldIndex] - part.center) * leafScale : data.positions[oldIndex];
                        position = Vector3.Max(data.bounds.min, Vector3.Min(data.bounds.max, position));
                        positions.Add(position); normals.Add(data.normals[oldIndex]); tangents.Add(data.tangents[oldIndex]); uvs.Add(data.uvs[oldIndex]);
                    }
                    indices.Add(newIndex);
                }
            }
            if (positions.Any(p => !float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z)))
                throw new InvalidOperationException("Non-finite canopy vertex.");
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetTangents(tangents); mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0, false); mesh.bounds = data.bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        private sealed class MeshData
        {
            public Vector3[] positions, normals;
            public Vector4[] tangents;
            public Vector2[] uvs;
            public int[] indices;
            public Bounds bounds;
        }
        private sealed class Part
        {
            public int id;
            public int[] vertices;
            public List<int> indices = new List<int>();
            public Vector3 center;
            public bool isCard;
        }
        [Serializable] private sealed class BuildReport { public TreeReport[] trees; }
        [Serializable] private sealed class TreeReport
        {
            public string prefab;
            public int originalCanopyTriangles, removedCollapsedTriangles, originalLeafCards;
            public int[] leafCards, canopyTriangles, treeTriangles;
        }
    }
}
