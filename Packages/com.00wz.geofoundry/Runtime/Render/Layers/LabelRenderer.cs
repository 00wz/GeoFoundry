using System.Collections.Generic;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Core.Handlers;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GeoFoundry.Render.Layers
{
    /// <summary>
    /// Draws label meshes independently of tile GameObjects. Share one renderer across the layers
    /// using the same atlas lifetime. All methods and layer callbacks run on the main thread.
    /// </summary>
    public sealed class LabelRenderer : System.IDisposable
    {
        private static readonly int DepthOcclusionId = Shader.PropertyToID("_GeoFoundryDepthOcclusion");
        private readonly List<LabelMap> _maps = new();
        private readonly List<Mesh> _submitted = new();
        private readonly System.Action _releaseResources;
        private int _submittedFrame = -1;
        private bool _running;
        private bool _disposed;
        internal readonly float FadeSeconds;
        internal readonly long FadeOutBudgetBytes;

        /// <param name="fadeSeconds">Seconds for a full transition in either direction; zero switches instantly.</param>
        /// <param name="fadeOutBudgetBytes">Per-map limit on hidden mesh buffers retained after eviction.</param>
        /// <param name="releaseResources">Optional release of shared materials and textures after disposal and the last queued draw.</param>
        public LabelRenderer(float fadeSeconds, long fadeOutBudgetBytes, System.Action releaseResources = null)
        {
            FadeSeconds = fadeSeconds;
            FadeOutBudgetBytes = fadeOutBudgetBytes;
            _releaseResources = releaseResources;
        }

        /// <summary>
        /// Takes ownership of a tile-local mesh on success. Supply one material per submesh using the
        /// GeoFoundry/Label phase convention. Materials are borrowed, not cloned or destroyed. Pass the
        /// map transform (not the tile root) to share a floating origin. The returned layer starts hidden.
        /// </summary>
        public ILayerHandlerInstance Register(Transform mapRoot, TileCoord coord, Mesh mesh, Material[] materials)
        {
            if (_disposed) throw new System.ObjectDisposedException(nameof(LabelRenderer));
            if (mesh == null) throw new System.ArgumentNullException(nameof(mesh));
            if (materials == null || materials.Length != mesh.subMeshCount || System.Array.Exists(materials, m => m == null))
                throw new System.ArgumentException("Expected a material for each submesh.", nameof(materials));
            return new LabelMeshInstance(MapFor(mapRoot), coord, mesh, materials);
        }

        private LabelMap MapFor(Transform mapRoot)
        {
            // Standalone tiles don't have a common floating origin.
            if (mapRoot != null)
                foreach (var map in _maps)
                    if (ReferenceEquals(map.MapRoot, mapRoot)) return map;

            var created = new LabelMap(this, mapRoot);
            _maps.Add(created);
            if (!_running)
            {
                _running = true;
                RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
                _ = RenderLoop();
            }
            return created;
        }

        // Advance once per frame, even without cameras. Only depth availability is camera-specific.
        private async Awaitable RenderLoop()
        {
            while (_running)
            {
                await Awaitable.NextFrameAsync();
                if (!_running) return;
                if (_submitted.Count > 0 && _submittedFrame != Time.frameCount) FlushSubmitted();
                for (int i = _maps.Count - 1; i >= 0; --i)
                {
                    var map = _maps[i];
                    try { map.Render(Time.unscaledDeltaTime); }
                    catch (System.Exception ex) { Debug.LogException(ex); }
                    if (map.Empty) _maps.RemoveAt(i);
                }
                if (_maps.Count == 0 && _submitted.Count == 0) Stop();
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera) =>
            Shader.SetGlobalFloat(DepthOcclusionId, HasDepthTexture(camera) ? 1f : 0f);

        private static bool HasDepthTexture(Camera camera)
        {
            if (camera.cameraType == CameraType.SceneView) return true;
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return data.requiresDepthTexture;
            return GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset && asset.supportsCameraDepthTexture;
        }

        internal void ReleaseMesh(LabelMap.Batch batch)
        {
            // RenderMesh submits for all cameras. Even a zero fade budget cannot reclaim a mesh
            // already queued this frame, or the materials and atlases referenced by that draw.
            if (Application.isPlaying && batch.SubmittedFrame == Time.frameCount)
            {
                _submittedFrame = batch.SubmittedFrame;
                _submitted.Add(batch.Mesh);
            }
            else if (Application.isPlaying) Object.Destroy(batch.Mesh);
            else Object.DestroyImmediate(batch.Mesh);
            batch.Mesh = null;
        }

        private void FlushSubmitted()
        {
            foreach (var mesh in _submitted) Object.Destroy(mesh);
            _submitted.Clear();
        }

        /// <summary>Stops new draws and registrations. A queued frame may still use the resources.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var map in _maps) map.Release();
            _maps.Clear();
            if (_submitted.Count > 0 && Application.isPlaying && !Application.exitCancellationToken.IsCancellationRequested)
                return; // The frame continuation will flush the queue and call Stop.
            FlushSubmitted();
            Stop();
        }

        private void Stop()
        {
            _running = false;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            if (_disposed) _releaseResources?.Invoke();
        }
    }
}
