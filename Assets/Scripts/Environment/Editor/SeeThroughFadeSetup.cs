using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using Luma.Environment.Rendering;

public static class SeeThroughFadeSetup
{
    const string Source = "Assets/Shaders/Package/Shaders/URP/Tree/FAE_TreeTrunk.shadergraph";
    const string Opaque = "Assets/Shaders/Environment/SeeThroughFade/OpaqueEnvironment.shadergraph";
    const string Config = "Assets/Resources/Rendering/SeeThroughFadeVariants.asset";

    [MenuItem("Tools/Luma/Rendering/Configure See Through Fade")]
    public static void Configure()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
        Folder("Assets/Shaders/Environment/SeeThroughFade"); Folder("Assets/Resources/Rendering");
        if (!File.Exists(Opaque))
        {
            AssetDatabase.CopyAsset(Source, Opaque);
            string graph = File.ReadAllText(Opaque).Replace("\"m_AlphaClip\": true", "\"m_AlphaClip\": false")
                .Replace("\"m_Path\": \"Universal Render Pipeline/FAE\"", "\"m_Path\": \"Luma/Environment\"");
            File.WriteAllText(Opaque, graph);
            AssetDatabase.ImportAsset(Opaque, ImportAssetOptions.ForceUpdate);
        }
        var opaque = AssetDatabase.LoadAssetAtPath<Shader>(Opaque);
        var cutout = AssetDatabase.LoadAssetAtPath<Shader>(Source);
        if (opaque == null || cutout == null || ShaderUtil.ShaderHasError(opaque)) throw new InvalidOperationException("Shader import failed.");
        var config = AssetDatabase.LoadAssetAtPath<FadeShaderVariants>(Config);
        if (config == null) { config = ScriptableObject.CreateInstance<FadeShaderVariants>(); AssetDatabase.CreateAsset(config, Config); }
        config.opaqueShader = opaque; config.fadeShader = cutout; EditorUtility.SetDirty(config);
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] {"Assets/Materials/Environment/Structures/House"}))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material.shader != cutout) continue;
            if (!FullyOpaque(material.GetTexture("_MainTex")))
                throw new InvalidOperationException("Material needs alpha clipping: " + material.name);
            Undo.RecordObject(material, "Optimize house shader");
            material.shader = opaque; material.renderQueue = -1; EditorUtility.SetDirty(material); changed++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("See-through fade configured; opaque house materials updated: " + changed);
    }
    static bool FullyOpaque(Texture texture)
    {
        if (texture == null) return true;
        var previous = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
        Texture2D readable = null;
        try
        {
            Graphics.Blit(texture, rt); RenderTexture.active = rt;
            readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0); readable.Apply();
            foreach (var color in readable.GetPixels32()) if (color.a < 255) return false;
            return true;
        }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); if (readable != null) UnityEngine.Object.DestroyImmediate(readable); }
    }
    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = path.Substring(0,path.LastIndexOf('/')); Folder(parent);
        AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1));
    }
}

