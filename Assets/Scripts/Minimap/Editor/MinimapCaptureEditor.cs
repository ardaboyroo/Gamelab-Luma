using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Luma.Minimap.Editor
{
    [CustomEditor(typeof(MinimapCapture))]
    public sealed class MinimapCaptureEditor : UnityEditor.Editor
    {
        private readonly BoxBoundsHandle frameHandle = new BoxBoundsHandle
        {
            axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Z
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var capture = (MinimapCapture)target;
            var automatic = serializedObject.FindProperty("fitSceneTerrains");
            var boundsProperty = serializedObject.FindProperty("mapBounds");
            var padding = serializedObject.FindProperty("mapPadding");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("textureResolution"));
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Capture frame", EditorStyles.boldLabel);
            bool wasAutomatic = automatic.boolValue;
            EditorGUILayout.PropertyField(automatic, new GUIContent("Fit Scene Terrains"));
            if (wasAutomatic && !automatic.boolValue)
            {
                // Begin with the existing terrain frame rather than the tiny fallback bounds.
                var bounds = capture.GetCaptureBounds();
                bounds.size = new Vector3(bounds.size.x - padding.floatValue * 2, bounds.size.y,
                    bounds.size.z - padding.floatValue * 2);
                boundsProperty.boundsValue = bounds;
            }
            using (new EditorGUI.DisabledScope(automatic.boolValue))
            {
                var bounds = boundsProperty.boundsValue;
                EditorGUI.BeginChangeCheck();
                var center = EditorGUILayout.Vector3Field("Frame Center", bounds.center);
                float width = EditorGUILayout.FloatField("Frame Width (X)", bounds.size.x);
                float depth = EditorGUILayout.FloatField("Frame Depth (Z)", bounds.size.z);
                float height = EditorGUILayout.FloatField("Vertical Range (Y)", bounds.size.y);
                if (EditorGUI.EndChangeCheck())
                    boundsProperty.boundsValue = new Bounds(center, new Vector3(Mathf.Max(1, width), Mathf.Max(1, height), Mathf.Max(1, depth)));
            }
            EditorGUILayout.PropertyField(padding, new GUIContent("Extra Border"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("heightAboveMap"));
            EditorGUILayout.HelpBox(automatic.boolValue
                ? "Turn off Fit Scene Terrains to crop out the mountains. Your current terrain frame becomes the starting frame."
                : "With Gizmos enabled, drag the frame edges in Scene view to crop, or drag the center handle to move it. The cyan outline includes Extra Border. Changes are captured when the scene starts; in Play mode use Refresh Map below.", MessageType.Info);
            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed) SceneView.RepaintAll();
            if (GUILayout.Button("View Capture Frame From Above"))
            {
                var view = SceneView.lastActiveSceneView;
                var bounds = capture.GetCaptureBounds();
                if (view != null) view.LookAt(bounds.center, Quaternion.Euler(90, 0, 0),
                    Mathf.Max(bounds.size.x, bounds.size.z) * 0.6f, true);
            }
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
                if (GUILayout.Button("Refresh Map")) capture.RefreshMap();
        }

        private void OnSceneGUI()
        {
            serializedObject.Update();
            if (serializedObject.FindProperty("fitSceneTerrains").boolValue) return;
            var capture = (MinimapCapture)target;
            var property = serializedObject.FindProperty("mapBounds");
            var bounds = capture.GetCaptureBounds();
            float padding = serializedObject.FindProperty("mapPadding").floatValue;
            using (new Handles.DrawingScope(Color.cyan, Matrix4x4.identity))
            {
                EditorGUI.BeginChangeCheck();
                var center = Handles.PositionHandle(bounds.center, Quaternion.identity);
                frameHandle.center = center;
                frameHandle.size = bounds.size;
                frameHandle.DrawHandle();
                if (EditorGUI.EndChangeCheck())
                {
                    property.boundsValue = new Bounds(frameHandle.center,
                        new Vector3(Mathf.Max(1, frameHandle.size.x - padding * 2), bounds.size.y,
                            Mathf.Max(1, frameHandle.size.z - padding * 2)));
                    serializedObject.ApplyModifiedProperties();
                }
                Handles.Label(frameHandle.center, "Minimap capture frame");
            }
        }
    }
}
