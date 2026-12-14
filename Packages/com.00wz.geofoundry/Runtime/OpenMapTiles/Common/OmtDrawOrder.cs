namespace GeoFoundry.OpenMapTiles
{
    /// <summary>
    /// Recommended material sorting priorities for the OpenMapTiles handlers.
    /// The render queue is 2000 + <c>_QueueOffset</c>. Set the offset on the material asset.
    /// Handlers warn in the Inspector if the assigned material differs from these values.
    /// </summary>
    /// <remarks>
    /// Terrain writes depth first so hills occlude distant features. Draped meshes test that depth
    /// without writing to it, so their render queues determine which coplanar features remain visible.
    /// For example, water polygons cover river centerlines and roads cross above water.
    /// Within a single mesh, draw items put casings below fills and bridges above surface roads.
    /// Buildings draw after the draped layers. Labels and icons use the transparent queue.
    /// </remarks>
    public static class OmtDrawOrder
    {
        public const int Terrain = -50;
        public const int Landuse = -48;
        public const int AerowayFill = -47;
        public const int Landcover = -46;
        public const int LandcoverOutline = -45;
        public const int Waterway = -44;
        public const int ParkFill = -43;
        public const int Water = -42;
        public const int ParkOutline = -40;
        public const int AerowayLines = -38;
        public const int LanduseOutline = -36;
        public const int TransportationAreas = -32;
        public const int Transportation = -30;
        public const int WaterwayBridges = -28;
        public const int MountainLines = -27;
        public const int Boundary = -26;
        public const int Building = 0;
    }
}
