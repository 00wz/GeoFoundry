using GeoFoundry.Core;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Core.Handlers;

namespace GeoFoundry.Render.Layers
{
    /// <summary>Owns two independent outputs of one layer, e.g. a tile hierarchy and a fading label mesh.</summary>
    public sealed class CompositeLayerInstance : ILayerHandlerInstance
    {
        internal ILayerHandlerInstance First { get; private set; }
        internal ILayerHandlerInstance Second { get; private set; }
        public TileMemoryUsage MemoryUsage { get; }

        public CompositeLayerInstance(ILayerHandlerInstance first, ILayerHandlerInstance second)
        {
            First = first ?? throw new System.ArgumentNullException(nameof(first));
            Second = second ?? throw new System.ArgumentNullException(nameof(second));
            MemoryUsage = first.MemoryUsage + second.MemoryUsage;
        }

        public void OnActiveChanged(bool active)
        {
            First?.OnActiveChanged(active);
            Second?.OnActiveChanged(active);
        }

        public void OnOriginShifted(MercatorPivot pivot)
        {
            First?.OnOriginShifted(pivot);
            Second?.OnOriginShifted(pivot);
        }

        public void Dispose()
        {
            var first = First;
            var second = Second;
            First = Second = null;
            try { first?.Dispose(); }
            finally { second?.Dispose(); }
        }
    }
}
