using System.Collections.Generic;
using GeoFoundry.Core.Coordinates;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace GeoFoundry.Render.Layers
{
    /// <summary>One map's label buffers. All operations run on the main thread.</summary>
    internal sealed class LabelMap
    {
        internal sealed class Batch
        {
            internal readonly double2 Center;
            internal readonly Material[] Materials;
            internal readonly long Bytes;
            internal Mesh Mesh;
            internal int Index = -1;
            internal int SubmittedFrame = -1;
            internal bool Active;
            internal bool Retired;
            internal float Phase;

            internal Batch(TileCoord coord, Mesh mesh, Material[] materials, long bytes)
            {
                Center = coord.CenterMeters();
                Mesh = mesh;
                Materials = materials;
                Bytes = bytes;
            }

            internal void Advance(float dt, float duration)
            {
                float target = Active ? 1f : 0f;
                if (Phase == target) return;
                Phase = duration <= 0f ? target : Mathf.MoveTowards(Phase, target, dt / duration);
            }
        }

        private static readonly int PhaseId = Shader.PropertyToID("_LabelPhase");
        private readonly LabelRenderer _runtime;
        private readonly HashSet<Batch> _owned = new(); // Includes dormant buffers, visited only on shutdown.
        private readonly List<Batch> _drawing = new();
        private readonly MaterialPropertyBlock _properties = new();
        private MercatorPivot _pivot;
        internal readonly Transform MapRoot;
        internal long RetiredBytes { get; private set; }
        internal bool Empty => _owned.Count == 0;
        internal int DrawingCount => _drawing.Count;

        internal LabelMap(LabelRenderer runtime, Transform mapRoot)
        {
            _runtime = runtime;
            MapRoot = mapRoot;
        }

        internal Batch Register(TileCoord coord, Mesh mesh, Material[] materials, long bytes)
        {
            var batch = new Batch(coord, mesh, materials, bytes);
            _owned.Add(batch);
            return batch;
        }

        // A rebase delivered by any attached layer also applies to the evicted buffers of this map.
        internal void SetPivot(MercatorPivot pivot) => _pivot = pivot;
        internal Vector3 Position(Batch batch) => (Vector3)_pivot.WorldFromMercator(batch.Center);

        internal void SetActive(Batch batch, bool active)
        {
            if (batch.Mesh == null) return;
            batch.Active = active;
            if (!active || batch.Index >= 0) return;
            batch.Index = _drawing.Count;
            _drawing.Add(batch);
        }

        internal void Unregister(Batch batch)
        {
            if (batch.Mesh == null) return; // Map or text resources were already torn down.
            // Reconciliation hides a tile before eviction. Direct disposal of a still-active layer
            // (e.g. cancellation or map shutdown) must not start a new animation.
            if (!batch.Active && batch.Phase > 0f && Application.isPlaying && _runtime.FadeSeconds > 0f &&
                RetiredBytes + batch.Bytes <= _runtime.FadeOutBudgetBytes)
            {
                batch.Retired = true;
                RetiredBytes += batch.Bytes;
                return;
            }
            StopDrawing(batch);
            ReleaseBuffer(batch);
        }

        private void StopDrawing(Batch batch)
        {
            if (batch.Index < 0) return;
            int last = _drawing.Count - 1;
            var moved = _drawing[last];
            _drawing[batch.Index] = moved;
            moved.Index = batch.Index;
            _drawing.RemoveAt(last);
            batch.Index = -1;
        }

        private void ReleaseBuffer(Batch batch)
        {
            if (batch.Retired) RetiredBytes -= batch.Bytes;
            _owned.Remove(batch);
            _runtime.ReleaseMesh(batch);
        }

        internal void Render(float dt)
        {
            if (!ReferenceEquals(MapRoot, null) && MapRoot == null)
            {
                Release();
                return;
            }
            bool visible = MapRoot == null || MapRoot.gameObject.activeInHierarchy;
            for (int i = _drawing.Count - 1; i >= 0; --i)
            {
                var batch = _drawing[i];
                batch.Advance(dt, _runtime.FadeSeconds);
                if (!batch.Active && (batch.Phase == 0f || (!visible && batch.Retired)))
                {
                    StopDrawing(batch);
                    if (batch.Retired) ReleaseBuffer(batch);
                }
                else if (visible && batch.Phase > 0f) Draw(batch);
            }
        }

        private void Draw(Batch batch)
        {
            var position = Position(batch);
            var matrix = Matrix4x4.Translate(position);
            var bounds = batch.Mesh.bounds;
            bounds.center += position;
            _properties.SetFloat(PhaseId, batch.Phase);
            batch.SubmittedFrame = Time.frameCount;
            for (int i = 0; i < batch.Materials.Length; i++)
            {
                var rp = new RenderParams(batch.Materials[i])
                {
                    worldBounds = bounds,
                    matProps = _properties,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                };
                Graphics.RenderMesh(rp, batch.Mesh, i, matrix);
            }
        }

        internal void Release()
        {
            foreach (var batch in _owned) _runtime.ReleaseMesh(batch);
            _owned.Clear();
            _drawing.Clear();
            RetiredBytes = 0;
        }
    }
}
