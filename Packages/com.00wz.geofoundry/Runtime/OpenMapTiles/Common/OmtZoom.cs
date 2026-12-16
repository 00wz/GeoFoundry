using GeoFoundry.Core.Coordinates;
using Unity.Mathematics;

namespace GeoFoundry.OpenMapTiles
{
    /// <summary>
    /// Scale conversions shared by the OpenMapTiles handlers. Scene units are Web Mercator meters (see
    /// <see cref="MercatorPivot"/>), and style sizes are pixels of the MapLibre convention, where the world at zoom
    /// <c>z</c> is <c>512 · 2^z</c> pixels wide.
    /// </summary>
    public static class OmtZoom
    {
        /// <summary>Length of the equator in Web Mercator meters: the width of the world in scene units.</summary>
        public const double WorldSizeMeters = 40075016.685578488;

        /// <summary>Tile size in pixels using the MapLibre zoom convention.</summary>
        public const double TilePixels = 512.0;

        /// <summary>Returns the size of one style pixel in Mercator meters at zoom <paramref name="zoom"/>.</summary>
        public static float MetersPerPixel(double zoom) => (float)(WorldSizeMeters / (TilePixels * math.pow(2.0, zoom)));

        /// <summary>
        /// Legacy helper for custom styles. Built-in labels no longer use screen-size predictions.
        /// Returns the range of display tiers covering a tile shown between
        /// <c>tileScreenSizePixels / 2</c> and <c>tileScreenSizePixels</c> pixels wide: tier <c>t</c> is the tile
        /// <c>512 · 2^t</c> pixels wide. The first tier has one tier of margin, because under a tilted camera the far
        /// side of a tile appears smaller than the tile selection estimates from its closest point.
        /// </summary>
        public static int2 LabelTierRange(float tileScreenSizePixels)
        {
            float s = math.max(1f, tileScreenSizePixels);
            int first = (int)math.floor(math.log2(s / (2f * (float)TilePixels)) + 1e-4f) - 1;
            int last = (int)math.ceil(math.log2(s / (float)TilePixels) - 1e-4f);
            return new int2(first, math.max(first, last));
        }

        /// <summary>
        /// Returns the display zoom from which the tile selection shows tiles of zoom <paramref name="tileZoom"/>: a
        /// tile is shown while it is between <c>tileScreenSizePixels / 2</c> and <c>tileScreenSizePixels</c> pixels
        /// wide, that is from <c>tileZoom + log2(tileScreenSizePixels / 1024)</c>.
        /// </summary>
        public static float TileShownFromZoom(int tileZoom, float tileScreenSizePixels) =>
            tileZoom + math.log2(math.max(1f, tileScreenSizePixels) / (2f * (float)TilePixels));

        /// <summary>
        /// Returns the factor converting real (ground) meters to Mercator meters at the tile's latitude:
        /// <c>1 / cos(latitude)</c>. Real-world sizes (road widths) are multiplied by it so that they match the
        /// Mercator-scaled footprints around them.
        /// </summary>
        public static float MercatorScale(TileCoord coord)
        {
            double2 center = coord.CenterMeters();
            double lat = 2.0 * math.atan(math.exp(center.y / 6378137.0)) - math.PI_DBL * 0.5;
            return (float)(1.0 / math.max(0.01, math.cos(lat)));
        }

        /// <summary>
        /// Returns a line width: the real width (converted to Mercator meters with <paramref name="mercatorScale"/>),
        /// but at least <paramref name="minPixels"/> screen pixels at the camera's pixel size (evaluated by the line
        /// shader, see <see cref="OmtLineWidth"/>), so that lines stay visible from afar and keep their
        /// physical size up close.
        /// </summary>
        public static OmtLineWidth LineWidth(float realMeters, float minPixels, float mercatorScale) =>
            new OmtLineWidth(realMeters * mercatorScale, minPixels);
    }
}
