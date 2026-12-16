#if UNITY_EDITOR
using System.Collections;
using System.Threading;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Core.Ground;
using GeoFoundry.Core.Handlers;
using GeoFoundry.Core.Mvt;
using GeoFoundry.Ground;
using GeoFoundry.OpenMapTiles;
using GeoFoundry.Render.Layers;
using GeoFoundry.Tests.PlayMode.Geometry;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace GeoFoundry.Tests.PlayMode.OpenMapTiles
{
    /// <summary>
    /// End-to-end runs of the shipped preset handlers (<c>Presets/OpenMapTiles</c>) on synthetic tiles: the assets,
    /// their material/font/atlas references, the runtime glyph atlases and the mesh layouts are exercised together.
    /// </summary>
    public sealed class OmtPresetHandlerTests
    {
        private SamplePresetAssets _presets;
        private string Presets => _presets.Root + "/";
        [OneTimeSetUp] public void ImportSamplePresets() => _presets = new SamplePresetAssets();
        [OneTimeTearDown] public void DeleteTestPresets() => _presets?.Dispose();
        private static readonly TileCoord Coord = new TileCoord(14, 9903, 5145);
        private static readonly MercatorPivot Frame = MercatorPivot.FromLonLat(37.6, 55.75);

        private static readonly int2[] Road = { new int2(100, 2000), new int2(2000, 2100), new int2(4000, 2000) };
        private static readonly int2[] Block = OmtTestTile.Square(500, 500, 1500, 1500);

        [UnityTest]
        public IEnumerator Transportation_BuildsLinesAreasAndOnewayArrows() => RunHandler("OmtTransportation",
            new OmtTestTile("transportation")
                .Line(Road, ("class", "primary"), ("oneway", 1))
                .Line(Road, ("class", "rail"), ("brunnel", "bridge"))
                .Line(Road, ("class", "minor"), ("brunnel", "tunnel"))
                .Polygon(Block, ("class", "path"), ("subclass", "pedestrian")),
            expectMeshes: 3, expectSubmeshesAtLeast: 1);

        [UnityTest]
        public IEnumerator Landcover_BuildsFillsAndOutlines() => RunHandler("OmtLandcover",
            new OmtTestTile("landcover")
                .Polygon(Block, ("class", "wood"), ("subclass", "forest"))
                .Polygon(Block, ("class", "farmland"), ("subclass", "farmland")),
            expectMeshes: 2);

        [Test]
        public void TextSettings_ProvideOverzoomAndTimeTransitions()
        {
            var settings = AssetDatabase.LoadAssetAtPath<OmtTextSettings>(Presets + "OmtTextSettings.asset");
            Assert.That(settings.OverzoomLevels, Is.GreaterThanOrEqualTo(3), "allow house numbers at Z17");
            Assert.That(settings.FadeSeconds, Is.Positive);
            Assert.That(settings.TextMaterial.HasProperty("_FadeRange"), Is.False);
        }

        [Test]
        public void Buildings_StillUseConfiguredTileScreenSize()
        {
            var building = AssetDatabase.LoadAssetAtPath<OmtBuildingHandler>(Presets + "OmtBuilding.asset");
            using var serialized = new SerializedObject(building);
            var size = (OmtTileScreenSize)serialized.FindProperty("_tileScreenSize").objectReferenceValue;
            Assert.That(size.MaxPixels, Is.GreaterThanOrEqualTo(1f));
        }

        [Test]
        public void TileScreenSize_WithoutAConfig_Assumes1024()
        {
            Assert.That(OmtTileScreenSize.PixelsOf(null), Is.EqualTo(1024f));
        }

        [UnityTest]
        public IEnumerator Building_Extrudes() => RunHandler("OmtBuilding",
            new OmtTestTile("building").Polygon(Block, ("render_height", 20.0), ("colour", "#aabbcc")),
            expectMeshes: 1);

        [UnityTest]
        public IEnumerator Building_ReadsNamedAndListedColours_AndTheSchemaDefaultHeight() => OmtTestTile.Run(async ct =>
        {
            using var tile = new OmtTestTile("building")
                .Polygon(Block, ("colour", "beige;brown"))
                .Polygon(Block, ("colour", " Firebrick "))
                .Polygon(Block, ("colour", "#aabbcc"))
                .Polygon(Block, ("colour", "browm"))
                .Polygon(Block)
                .Build();
            var props = await AsyncBuildingPropertyReader.ReadAsync(tile.GetLayer(0), BuildingPropertyOptions.Default, ct);
            Assert.That(props, Is.Not.Null);
            try
            {
                var colors = props.Value.Colors;
                Assert.That(colors[0], Is.EqualTo(new Color32(245, 245, 220, 255)), "the first value of a list");
                Assert.That(colors[1], Is.EqualTo(new Color32(178, 34, 34, 255)), "names in any case, trimmed");
                Assert.That(colors[2], Is.EqualTo(new Color32(0xaa, 0xbb, 0xcc, 255)));
                Assert.That(colors[3], Is.EqualTo(new Color32(255, 255, 255, 255)), "unknown values keep the default");
                Assert.That(props.Value.TopMeters[4], Is.EqualTo(5f), "the schema's 5 m without render_height");
            }
            finally
            {
                props.Value.Dispose();
            }
        });

        [UnityTest]
        public IEnumerator PeakWithoutEle_AndAirportWithoutIata_AreNotLabeled() => OmtTestTile.Run(async ct =>
        {
            await RunEmpty("OmtMountainPeak", new OmtTestTile("mountain_peak")
                .Point(2048, 2048, ("class", "peak"), ("name", "Hill"), ("rank", 1)), ct);
            await RunEmpty("OmtAerodromeLabel", new OmtTestTile("aerodrome_label")
                .Point(2048, 2048, ("class", "military"), ("name", "Airfield"), ("icao", "UUMB")), ct);
        });

        [UnityTest]
        public IEnumerator Place_BuildsTextLabelsWithRuntimeFontAtlas() => RunHandler("OmtPlace",
            new OmtTestTile("place")
                .Point(2048, 2048, ("class", "city"), ("name", "Москва"), ("name:en", "Moscow"), ("capital", 2), ("rank", 1))
                .Point(1000, 3000, ("class", "suburb"), ("name", "Arbat"), ("rank", 5)),
            expectMeshes: 1, expectSubmeshesAtLeast: 2);

        [UnityTest]
        public IEnumerator Poi_BuildsIconsAndNames() => RunHandler("OmtPoi",
            new OmtTestTile("poi").Point(2048, 2048, ("class", "cafe"), ("subclass", "cafe"), ("name", "Coffee"), ("rank", 1)),
            expectMeshes: 1, expectSubmeshesAtLeast: 2);

        [UnityTest]
        public IEnumerator TransportationName_BuildsNamesAndShields() => RunHandler("OmtTransportationName",
            new OmtTestTile("transportation_name")
                .Line(Road, ("class", "motorway"), ("name", "Ring Road"), ("ref", "M1")),
            expectMeshes: 1, expectSubmeshesAtLeast: 2);

        [UnityTest]
        public IEnumerator Boundary_Water_Waterway_Park_Aeroway_Landuse_Build() => OmtTestTile.Run(async ct =>
        {
            await RunOnce("OmtBoundary", new OmtTestTile("boundary").Line(Road, ("admin_level", 2), ("disputed", 1)), 1, 0, ct);
            await RunOnce("OmtWater", new OmtTestTile("water").Polygon(Block, ("class", "lake")), 1, 0, ct);
            await RunOnce("OmtWaterway", new OmtTestTile("waterway")
                .Line(Road, ("class", "river"), ("name", "Moskva"))
                .Line(Road, ("class", "canal"), ("brunnel", "bridge")), 3, 1, ct);
            // Fill and outline; park names end at zoom 12, below the labels' zooms on this z14 tile.
            await RunOnce("OmtPark", new OmtTestTile("park")
                .Polygon(Block, ("class", "national_park"))
                .Point(1000, 1000, ("class", "national_park"), ("name", "Losiny Ostrov"), ("rank", 1)), 2, 0, ct);
            await RunOnce("OmtAeroway", new OmtTestTile("aeroway")
                .Polygon(Block, ("class", "aerodrome"))
                .Line(Road, ("class", "runway"), ("ref", "06/24")), 3, 1, ct);
            await RunOnce("OmtLanduse", new OmtTestTile("landuse").Polygon(Block, ("class", "residential")), 2, 0, ct);
        });

        [UnityTest]
        public IEnumerator Labels_Housenumber_Peak_Aerodrome_WaterName_Build() => OmtTestTile.Run(async ct =>
        {
            await RunOnce("OmtHousenumber", new OmtTestTile("housenumber").Point(2048, 2048, ("housenumber", "12/3")), 1, 1, ct);
            await RunOnce("OmtMountainPeak", new OmtTestTile("mountain_peak")
                .Point(2048, 2048, ("class", "peak"), ("name", "Elbrus"), ("ele", 5642), ("rank", 1)), 1, 2, ct);
            await RunOnce("OmtAerodromeLabel", new OmtTestTile("aerodrome_label")
                .Point(2048, 2048, ("class", "international"), ("name", "Sheremetyevo"), ("iata", "SVO")), 1, 2, ct);
            await RunOnce("OmtWaterName", new OmtTestTile("water_name")
                .Point(2048, 2048, ("class", "lake"), ("name", "Lake"))
                .Line(Road, ("class", "lake"), ("name", "Lake line")), 1, 1, ct);
        });

        [UnityTest]
        public IEnumerator Labels_ReverseFromCurrentOpacity_AndFinishAfterEviction() => OmtTestTile.Run(async ct =>
        {
            var settings = AssetDatabase.LoadAssetAtPath<OmtTextSettings>(Presets + "OmtTextSettings.asset");
            var handler = AssetDatabase.LoadAssetAtPath<OmtLayerHandler>(Presets + "OmtPlace.asset");
            var map = new GameObject("Map");
            var root = new GameObject("Tile");
            root.transform.SetParent(map.transform, false);
            using var tile = new OmtTestTile("place").Point(2048, 2048, ("class", "town"), ("name", "Town"), ("rank", 1)).Build();
            using var ground = new FlatGroundGridProvider();
            LabelMeshInstance labels = null;
            try
            {
                var grid = GroundTestUtils.FlatGrid(ground, Coord);
                var grids = new TileGroundGrids(grid, default, default, default, default, default, default, default, default);
                var ctx = new LayerLoadContext(tile.GetLayer(0), Coord, root.transform, new MercatorPivot(Coord.CenterMeters()), grids, ct);
                labels = (LabelMeshInstance)await handler.OnLayerLoadedAsync(ctx);
                var renderer = labels.Map;
                var otherRoot = new GameObject("Another tile");
                otherRoot.transform.SetParent(map.transform, false);
                using var live = await handler.OnLayerLoadedAsync(new LayerLoadContext(tile.GetLayer(0), Coord,
                    otherRoot.transform, Frame, grids, ct));
                var batch = labels.Batch;
                Assert.That(renderer.DrawingCount, Is.Zero, "preloaded meshes stay out of the frame loop");
                labels.OnOriginShifted(Frame);
                labels.OnActiveChanged(false);
                batch.Advance(1f, 1f);
                Assert.That(batch.Phase, Is.Zero, "preloaded tile");
                labels.OnActiveChanged(true);
                batch.Advance(0.5f, 1f);
                Assert.That(batch.Phase, Is.EqualTo(0.5f));
                root.SetActive(false);
                labels.OnActiveChanged(false);
                batch.Advance(0.25f, 1f);
                Assert.That(batch.Phase, Is.EqualTo(0.25f));
                labels.OnActiveChanged(true);
                labels.OnActiveChanged(false);
                labels.OnActiveChanged(true);
                batch.Advance(0.25f, 1f);
                Assert.That(batch.Phase, Is.EqualTo(0.5f));
                batch.Advance(0f, 0f);
                Assert.That(batch.Phase, Is.EqualTo(1f), "zero duration");

                labels.OnActiveChanged(false);
                labels.Dispose();
                labels.Dispose();
                Object.DestroyImmediate(root);
                Assert.That(renderer.RetiredBytes, Is.EqualTo(batch.Bytes).And.Positive);
                live.OnOriginShifted(new MercatorPivot(Coord.CenterMeters() - new double2(10, 20)));
                Assert.That(renderer.DrawingCount, Is.EqualTo(1), "reversals never duplicate the batch");
                labels.OnOriginShifted(Frame);
                labels.OnActiveChanged(true);
                Assert.That(labels.Batch, Is.Null);
                Assert.That(renderer.Position(batch), Is.EqualTo(new Vector3(10, 0, 20)), "retired mesh follows the map pivot");
                renderer.Render(settings.FadeSeconds / 2f);
                Assert.That(batch.Phase, Is.EqualTo(0.5f).Within(1e-5f));
                Assert.That(batch.Mesh, Is.Not.Null);
                renderer.Render(settings.FadeSeconds);
                Assert.That(batch.Mesh, Is.Null);
                Assert.That(renderer.RetiredBytes, Is.Zero);
                Assert.That(renderer.DrawingCount, Is.Zero);
                live.Dispose(); // Never active.
                Assert.That(renderer.Empty, Is.True);
            }
            finally
            {
                labels?.Dispose();
                Object.DestroyImmediate(map);
            }
        });

        private IEnumerator RunHandler(string asset, OmtTestTile tile, int expectMeshes, int expectSubmeshesAtLeast = 0) =>
            OmtTestTile.Run(ct => RunOnce(asset, tile, expectMeshes, expectSubmeshesAtLeast, ct));

        private async Awaitable RunEmpty(string asset, OmtTestTile tileBuilder, CancellationToken ct)
        {
            var handler = AssetDatabase.LoadAssetAtPath<OmtLayerHandler>(Presets + asset + ".asset");
            Assert.That(handler, Is.Not.Null, $"preset {asset} loads");

            using var tile = tileBuilder.Build();
            using var ground = new FlatGroundGridProvider();
            var root = new GameObject("TileRoot");
            ILayerHandlerInstance instance = null;
            try
            {
                var grid = GroundTestUtils.FlatGrid(ground, Coord);
                var grids = new TileGroundGrids(grid, default, default, default, default, default, default, default, default);
                instance = await handler.OnLayerLoadedAsync(new LayerLoadContext(tile.GetLayer(0), Coord, root.transform, Frame, grids, ct));
                Assert.That(instance, Is.Null, $"{asset} builds nothing");
            }
            finally
            {
                instance?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        private async Awaitable RunOnce(string asset, OmtTestTile tileBuilder, int expectMeshes,
            int expectSubmeshesAtLeast, CancellationToken ct)
        {
            var handler = AssetDatabase.LoadAssetAtPath<OmtLayerHandler>(Presets + asset + ".asset");
            Assert.That(handler, Is.Not.Null, $"preset {asset} loads");

            using var tile = tileBuilder.Build();
            using var ground = new FlatGroundGridProvider();
            var root = new GameObject("TileRoot");
            ILayerHandlerInstance instance = null;
            try
            {
                var grid = GroundTestUtils.FlatGrid(ground, Coord);
                var grids = new TileGroundGrids(grid, default, default, default, default, default, default, default, default);
                var ctx = new LayerLoadContext(tile.GetLayer(0), Coord, root.transform, Frame, grids, ct);
                instance = await handler.OnLayerLoadedAsync(ctx);

                Assert.That(instance, Is.Not.Null, $"{asset} builds content");
                var renderers = root.GetComponentsInChildren<MeshRenderer>();
                var labels = (instance is CompositeLayerInstance composite ? composite.First : instance) as LabelMeshInstance;
                var batch = labels?.Batch;
                bool expectLabels = expectSubmeshesAtLeast > 0;
                Assert.That(labels != null, Is.EqualTo(expectLabels), $"{asset} submits labels without a renderer");
                Assert.That(renderers.Length, Is.EqualTo(expectMeshes - (expectLabels ? 1 : 0)), $"{asset} geometry count");
                foreach (var r in renderers)
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    Assert.That(mesh.vertexCount, Is.GreaterThan(0), r.name);
                    Assert.That(r.sharedMaterials.Length, Is.EqualTo(mesh.subMeshCount), r.name);
                    foreach (var m in r.sharedMaterials) Assert.That(m, Is.Not.Null, r.name);
                }
                if (labels != null)
                {
                    Assert.That(batch.Mesh.vertexCount, Is.GreaterThan(0));
                    Assert.That(batch.Mesh.isReadable, Is.False);
                    Assert.That(batch.Mesh.subMeshCount, Is.GreaterThanOrEqualTo(Mathf.Max(1, expectSubmeshesAtLeast)));
                    Assert.That(batch.Materials.Length, Is.EqualTo(batch.Mesh.subMeshCount));
                    foreach (var material in batch.Materials) Assert.That(material.HasProperty("_LabelPhase"), Is.True);
                    var memory = GeoFoundry.Core.MeshMemory.Measure(batch.Mesh);
                    foreach (var r in renderers) memory += GeoFoundry.Core.MeshMemory.Measure(r.GetComponent<MeshFilter>().sharedMesh);
                    Assert.That(instance.MemoryUsage, Is.EqualTo(memory), "ordinary and label meshes counted exactly once");
                    if (renderers.Length == 0) Assert.That(root.transform.childCount, Is.Zero);
                }
                Assert.That(instance.MemoryUsage.Equals(GeoFoundry.Core.TileMemoryUsage.Zero), Is.False, "memory is accounted");
            }
            finally
            {
                instance?.Dispose();
                Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
