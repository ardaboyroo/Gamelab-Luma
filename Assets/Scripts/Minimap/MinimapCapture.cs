using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Luma.Minimap
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class MinimapCapture : MonoBehaviour
    {
        [SerializeField, Range(256, 4096)] private int textureResolution = 1024;
        [SerializeField, Tooltip("Fit active terrains in this scene. Turn off to use the manual bounds below.")] private bool fitSceneTerrains = true;
        [SerializeField] private Bounds mapBounds = new Bounds(Vector3.zero, new Vector3(200, 100, 200));
        [SerializeField, Min(0)] private float mapPadding = 10f;
        [SerializeField, Min(1)] private float heightAboveMap = 50f;

        private Camera captureCamera;
        private Matrix4x4 capturedWorldToCamera;
        private Matrix4x4 capturedProjection;
        public RenderTexture Texture { get; private set; }
        public bool IsReady { get; private set; }
        public event Action Captured;

        private void Awake()
        {
            captureCamera = GetComponent<Camera>();
            captureCamera.enabled = false;
            Texture = new RenderTexture(textureResolution, textureResolution, 24, RenderTextureFormat.ARGB32)
            {
                name = "Minimap (runtime)", antiAliasing = 1, useMipMap = false,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            Texture.Create();
            captureCamera.targetTexture = Texture;
        }

        private IEnumerator Start()
        {
            // Let scene objects finish Start before taking the single cached picture.
            yield return null;
            RefreshMap();
        }

        public void RefreshMap()
        {
            if (!isActiveAndEnabled || Texture == null) return;
            var bounds = mapBounds;
            if (fitSceneTerrains)
            {
                bool found = false;
                foreach (var terrain in Terrain.activeTerrains)
                {
                    if (terrain.gameObject.scene != gameObject.scene || terrain.terrainData == null) continue;
                    var terrainBounds = new Bounds(terrain.transform.position + terrain.terrainData.size * 0.5f, terrain.terrainData.size);
                    if (!found) { bounds = terrainBounds; found = true; }
                    else bounds.Encapsulate(terrainBounds);
                }
            }
            captureCamera.enabled = false;
            captureCamera.orthographic = true;
            captureCamera.aspect = 1;
            captureCamera.orthographicSize = Mathf.Max(1f, Mathf.Max(bounds.size.x, bounds.size.z) * 0.5f + mapPadding);
            captureCamera.transform.SetPositionAndRotation(
                new Vector3(bounds.center.x, bounds.max.y + heightAboveMap, bounds.center.z), Quaternion.Euler(90, 0, 0));
            captureCamera.nearClipPlane = 0.1f;
            captureCamera.farClipPlane = Mathf.Max(1, bounds.size.y + heightAboveMap * 2);
            captureCamera.targetTexture = Texture;
            if (!Texture.IsCreated()) Texture.Create();

            if (GraphicsSettings.currentRenderPipeline == null) captureCamera.Render();
            else
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = Texture };
                if (!RenderPipeline.SupportsRenderRequest(captureCamera, request))
                {
                    Debug.LogError("The active render pipeline does not support the minimap render request.", this);
                    return;
                }
                RenderPipeline.SubmitRenderRequest(captureCamera, request);
            }
            capturedWorldToCamera = captureCamera.worldToCameraMatrix;
            capturedProjection = captureCamera.projectionMatrix;
            IsReady = true;
            Captured?.Invoke();
        }

        public Vector2 WorldToMapPoint(Vector3 worldPosition)
        {
            // Use the matrices of the cached picture, even if the camera is moved afterwards.
            Vector3 clip = capturedProjection.MultiplyPoint(capturedWorldToCamera.MultiplyPoint(worldPosition));
            return new Vector2((clip.x + 1) * 0.5f, (1 - clip.y) * 0.5f);
        }

        private void OnDisable()
        {
            if (captureCamera != null) captureCamera.enabled = false;
        }

        private void OnDestroy()
        {
            if (captureCamera != null) captureCamera.targetTexture = null;
            if (Texture == null) return;
            Texture.Release();
            Destroy(Texture);
        }
    }
}
