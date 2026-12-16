using GeoFoundry.Core;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Core.Handlers;
using UnityEngine;

namespace GeoFoundry.Render.Layers
{
    /// <summary>A tile's registration. The renderer never needs the tile or its handler to finish a fade.</summary>
    internal sealed class LabelMeshInstance : ILayerHandlerInstance
    {
        internal LabelMap Map { get; private set; }
        internal LabelMap.Batch Batch { get; private set; }
        public TileMemoryUsage MemoryUsage { get; }

        internal LabelMeshInstance(LabelMap renderer, TileCoord coord, Mesh mesh, Material[] materials)
        {
            mesh.UploadMeshData(markNoLongerReadable: true);
            MemoryUsage = MeshMemory.Measure(mesh);
            Map = renderer;
            Batch = renderer.Register(coord, mesh, materials, MemoryUsage.GpuBytes);
        }

        public void OnOriginShifted(MercatorPivot newPivot) => Map?.SetPivot(newPivot);
        public void OnActiveChanged(bool active) => Map?.SetActive(Batch, active);

        public void Dispose()
        {
            var renderer = Map;
            var batch = Batch;
            Map = null;
            Batch = null;
            renderer?.Unregister(batch);
        }
    }
}
