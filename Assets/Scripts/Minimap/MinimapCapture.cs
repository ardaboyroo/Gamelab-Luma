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
        [SerializeField, Range(256, 4096), Tooltip("Maximum texture dimension. The other dimension follows the capture frame's aspect ratio.")] private int textureResolution = 1024;
        [SerializeField, Tooltip("Include the entire terrain. Turn off to crop the map using the capture frame and Scene view handles.")] private bool fitSceneTerrains = true;
        [SerializeField, Tooltip("World-space capture area. X is width, Z is depth; Y defines the vertical range of visible geometry.")] private Bounds mapBounds = new Bounds(Vector3.zero, new Vector3(200, 100, 200));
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
            ConfigureCamera(GetCaptureBounds());
            EnsureTexture();
        }

        private void EnsureTexture()
        {
            float aspect = captureCamera.aspect;
            int width = aspect >= 1 ? textureResolution : Mathf.Max(1, Mathf.RoundToInt(textureResolution * aspect));
            int height = aspect >= 1 ? Mathf.Max(1, Mathf.RoundToInt(textureResolution / aspect)) : textureResolution;
            if (Texture != null && Texture.width == width && Texture.height == height && Texture.IsCreated()) return;
            captureCamera.targetTexture = null;
            if (Texture != null) { Texture.Release(); Destroy(Texture); }
            Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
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

        public Bounds GetCaptureBounds()
        {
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
            bounds.size = new Vector3(Mathf.Max(1, bounds.size.x) + mapPadding * 2,
                Mathf.Max(1, bounds.size.y), Mathf.Max(1, bounds.size.z) + mapPadding * 2);
            return bounds;
        }

        private void ConfigureCamera(Bounds bounds)
        {
            captureCamera.enabled = false;
            captureCamera.orthographic = true;
            captureCamera.aspect = bounds.size.x / bounds.size.z;
            captureCamera.orthographicSize = bounds.size.z * 0.5f;
            captureCamera.transform.SetPositionAndRotation(
                new Vector3(bounds.center.x, bounds.max.y + heightAboveMap, bounds.center.z), Quaternion.Euler(90,0,180));
            captureCamera.nearClipPlane = 0.1f;
            captureCamera.farClipPlane = Mathf.Max(1, bounds.size.y + heightAboveMap * 2);
        }

        public void RefreshMap()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || captureCamera == null) return;
            ConfigureCamera(GetCaptureBounds());
            EnsureTexture();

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

        private void OnValidate()
        {
            textureResolution = Mathf.Clamp(textureResolution, 256, 4096);
            mapPadding = Mathf.Max(0, mapPadding);
            heightAboveMap = Mathf.Max(1, heightAboveMap);
            mapBounds.size = new Vector3(Mathf.Max(1, mapBounds.size.x), Mathf.Max(1, mapBounds.size.y), Mathf.Max(1, mapBounds.size.z));
        }

        private void OnDrawGizmosSelected()
        {
            var bounds = GetCaptureBounds();
            var center = bounds.center;
            // This outline is the exact horizontal area captured, including padding.
            var oldColor = Gizmos.color;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(center, new Vector3(bounds.size.x, 0, bounds.size.z));
            Gizmos.color = oldColor;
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
