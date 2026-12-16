using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace GeoFoundry.OpenMapTiles
{
    /// <summary>Chains the label layouts of each tile in readiness order. Reservations never cross tiles.</summary>
    internal sealed class OmtLabelPlacement
    {
        private readonly Dictionary<Transform, TileOccupancy> _tiles = new();
        private readonly List<Transform> _stale = new();

        private sealed class TileOccupancy
        {
            private NativeParallelMultiHashMap<int, float4> _boxes = new(256, Allocator.Persistent);
            private JobHandle _lastLayout;

            internal JobHandle Schedule(OmtLabelLayoutJob layout)
            {
                layout.Occupancy = _boxes;
                _lastLayout = layout.Schedule(_lastLayout);
                return _lastLayout;
            }

            internal void Dispose()
            {
                _lastLayout.Complete();
                _boxes.Dispose();
            }
        }

        internal JobHandle Schedule(Transform tileRoot, OmtLabelLayoutJob layout)
        {
            if (_tiles.TryGetValue(tileRoot, out var existing)) return existing.Schedule(layout);

            // A destroyed root compares equal to null; its key object stays usable for removal.
            foreach (var kv in _tiles)
                if (kv.Key == null) _stale.Add(kv.Key);
            foreach (var key in _stale)
            {
                _tiles[key].Dispose();
                _tiles.Remove(key);
            }
            _stale.Clear();
            var occupancy = new TileOccupancy();
            _tiles.Add(tileRoot, occupancy);
            return occupancy.Schedule(layout);
        }

        internal void Dispose()
        {
            foreach (var kv in _tiles) kv.Value.Dispose();
            _tiles.Clear();
        }
    }
}
