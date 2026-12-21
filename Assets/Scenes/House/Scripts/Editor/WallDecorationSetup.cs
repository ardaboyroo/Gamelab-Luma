using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Rebuilds the wall inventory from the supplied artwork without changing its import settings.
public static class WallDecorationSetup
{
    const string ScenePath = "Assets/Scenes/House/HouseInterior.unity";
    const string ArtRoot = "Assets/Resources/Sprites/Interior Wall Decorations";
    const string DataRoot = "Assets/Scenes/House/Data/Wall Decorations";
    const string PrefabRoot = "Assets/Resources/Prefabs/Interior Wall Decorations";

    [MenuItem("Tools/Housing/Set Up Wall Decorations")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play Mode before setting up wall decorations.");
        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var roots = scene.GetRootGameObjects();
            var ui = roots.SelectMany(r => r.GetComponentsInChildren<HouseUIController>(true)).Single();
            var placement = ui.placement;
            var floor = placement.grid;
            var items = new List<FurnitureData>();
            EnsureFolder(DataRoot);
            EnsureFolder(PrefabRoot);
            foreach (string path in Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
            {
                string assetPath = path.Replace('\\', '/');
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (!sprite) throw new InvalidOperationException("Expected a sprite at " + assetPath);
                string category = assetPath.Contains("/Windows/") ? "Windows" : "Posters";
                string id = Path.GetFileNameWithoutExtension(path);
                EnsureFolder(DataRoot + "/" + category);
                EnsureFolder(PrefabRoot + "/" + category);
                var size = category == "Windows" ? new Vector2Int(2, 2) : new Vector2Int(1, 2);
                string dataPath = DataRoot + "/" + category + "/" + id + ".asset";
                var data = AssetDatabase.LoadAssetAtPath<FurnitureData>(dataPath);
                if (!data)
                {
                    data = ScriptableObject.CreateInstance<FurnitureData>();
                    AssetDatabase.CreateAsset(data, dataPath);
                }
                data.surface = FurnitureSurface.Wall;
                data.displayName = DisplayName(id);
                data.icon = sprite;
                data.size = size;
                // SpriteRenderer lies in XY, with its visible face toward local -Z.
                var go = new GameObject(id);
                var art = new GameObject("Artwork");
                art.transform.SetParent(go.transform, false);
                var renderer = art.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                float scale = Mathf.Min(size.x * floor.cellSize / sprite.bounds.size.x,
                    size.y * floor.cellSize / sprite.bounds.size.y) * 1.08f;
                art.transform.localScale = Vector3.one * scale;
                var collider = go.AddComponent<BoxCollider>();
                collider.size = new Vector3(sprite.bounds.size.x * scale, sprite.bounds.size.y * scale, 0.06f);
                data.prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabRoot + "/" + category + "/" + id + ".prefab");
                UnityEngine.Object.DestroyImmediate(go);
                EditorUtility.SetDirty(data);
                items.Add(data);
            }
            Undo.RecordObject(ui, "Add wall decoration inventory");
            ui.wallDecorationInventory = items;
            var grids = new List<GridManager>();
            foreach (var wall in ui.surfaces.wallRenderers)
            {
                var bounds = wall.bounds;
                Vector3 normal = floor.GridCenter - bounds.center;
                normal.y = 0;
                normal = Mathf.Abs(normal.x) > Mathf.Abs(normal.z)
                    ? new Vector3(Mathf.Sign(normal.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(normal.z));
                string name = "Decoration Grid - " + wall.name;
                var existing = roots.SelectMany(r => r.GetComponentsInChildren<GridManager>(true))
                    .FirstOrDefault(g => g.surface == FurnitureSurface.Wall && g.wallRenderer == wall);
                var go = existing ? existing.gameObject : new GameObject(name);
                if (!existing) SceneManager.MoveGameObjectToScene(go, scene);
                var grid = existing ? existing : go.AddComponent<GridManager>();
                grid.surface = FurnitureSurface.Wall;
                grid.wallRenderer = wall;
                grid.cellSize = floor.cellSize;
                float width = Mathf.Abs(normal.z) > 0.5f ? bounds.size.x : bounds.size.z;
                grid.width = Mathf.FloorToInt(width / grid.cellSize);
                grid.height = Mathf.FloorToInt(bounds.size.y / grid.cellSize);
                go.transform.rotation = Quaternion.LookRotation(normal, Vector3.up);
                go.transform.position = bounds.center - go.transform.right * width * 0.5f
                    - Vector3.up * bounds.size.y * 0.5f + normal * 0.04f;
                grids.Add(grid);
                EditorUtility.SetDirty(grid);
            }
            Undo.RecordObject(placement, "Connect wall grids");
            placement.wallGrids = grids.ToArray();
            EditorUtility.SetDirty(placement);
            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    static string DisplayName(string id)
    {
        switch (id)
        {
            case "window_modern": return "Modern raam";
            case "window_gothic": return "Gothic raam";
            case "window_cozy": return "Knus raam";
            case "window_bubble": return "Rond raam";
            case "pictureframe_sunflowers": return "Zonnebloemen";
            case "pictureframe_pearl_earring": return "Meisje met de parel";
            case "pictureframe_night_sky": return "Sterrennacht";
            default: return id.Replace("poster_", "Poster ");
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
