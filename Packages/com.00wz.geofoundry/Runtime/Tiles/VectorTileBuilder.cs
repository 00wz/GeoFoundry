using System;
using System.Collections.Generic;
using System.Threading;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Core.Ground;
using GeoFoundry.Core.Handlers;
using GeoFoundry.Core.Mvt;
using UnityEngine;

namespace GeoFoundry.Tiles
{
    /// <summary>
    /// Builds the vector geometry of one tile: passes the grids to handlers via <see cref="LayerLoadContext.Grids"/>,
    /// iterates the MVT layers and attaches each successfully built instance to the tile as soon as it is ready
    /// (<see cref="TileData.AttachLayerInstance"/> immediately synchronizes it with the current floating-origin
    /// pivot, closing the race window between layers of one tile).
    ///
    /// Handlers are called only through <see cref="ILayerHandler.OnLayerLoadedAsync"/> and build geometry with
    /// Jobs/Burst without blocking the main thread.
    ///
    /// Handlers start in traversal and registration order and may finish in any order. A handler failure is
    /// logged independently. Every started handler finishes before the caller can release the tile and grids.
    /// </summary>
    internal static class VectorTileBuilder
    {
        public static async Awaitable BuildAsync(
            NativeMvtTile tile,
            TileCoord coord,
            TileData tileData,
            MercatorPivot localFrame,
            TileGroundGrids grids,
            LayerHandlerRegistry handlerRegistry,
            CancellationToken ct)
        {
            var pending = new List<Awaitable>(tile.Layers.Count);
            try
            {
                for (int li = 0; li < tile.Layers.Count; li++)
                {
                    var layer = tile.Layers[li];
                    string layerName = layer.Name.ToString();
                    foreach (var handler in handlerRegistry.Get(layerName))
                    {
                        ct.ThrowIfCancellationRequested();
                        var ctx = new LayerLoadContext(
                            layer, coord, tileData.Root, localFrame,
                            grids, ct);
                        pending.Add(BuildHandlerAsync(handler, ctx, tileData, layerName));
                    }
                }
            }
            finally
            {
                // Drain even if dispatch was interrupted. Each operation owns its error and attaches its
                // result immediately, so the join order cannot delay a ready layer or its budget accounting.
                foreach (var operation in pending) await operation;
            }
            ct.ThrowIfCancellationRequested();
        }

        private static async Awaitable BuildHandlerAsync(ILayerHandler handler, LayerLoadContext ctx,
            TileData tileData, string layerName)
        {
            try
            {
                var instance = await handler.OnLayerLoadedAsync(ctx);
                if (instance != null)
                {
                    await Awaitable.MainThreadAsync();
                    tileData.AttachLayerInstance(instance);
                }
            }
            catch (Exception ex)
            {
                if (!ctx.Ct.IsCancellationRequested)
                    Debug.LogError($"[GeoFoundry] Handler {handler.GetType().Name} on '{layerName}' failed for {ctx.TileCoord}: {ex}");
            }
        }
    }
}
