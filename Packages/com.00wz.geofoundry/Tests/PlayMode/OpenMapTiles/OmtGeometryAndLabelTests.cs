using System.Collections;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Geometry;
using GeoFoundry.Ground;
using GeoFoundry.OpenMapTiles;
using GeoFoundry.Tests.PlayMode.Geometry;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace GeoFoundry.Tests.PlayMode.OpenMapTiles
{
    /// <summary>
    /// Draw-list geometry (<see cref="OmtLineMesh.BuildAsync"/>, the draw-item overload of
    /// <see cref="AsyncGeometryWorker.BuildSurfaceMeshAsync(GeoFoundry.Core.Mvt.NativeMvtLayer, NativeArray{SurfaceDrawItem}, TileCoord, GeoFoundry.Core.Ground.GroundGrid, MercatorPivot, float, System.Threading.CancellationToken)"/>),
    /// <see cref="GroundAnchors"/> and the label layout (<see cref="OmtLabelLayoutJob"/>) on synthetic data.
    /// </summary>
    public sealed class OmtGeometryAndLabelTests
    {
        private static readonly TileCoord Coord = new TileCoord(14, 9903, 5145);
        private static readonly MercatorPivot Frame = MercatorPivot.FromLonLat(37.6, 55.75);

        [UnityTest]
        public IEnumerator LineMesh_DrawItems_WriteLineAttributes_AndOutlinePolygons() => OmtTestTile.Run(async ct =>
        {
            using var tile = new OmtTestTile("t")
                .Line(new[] { new int2(500, 500), new int2(3500, 500) })
                .Polygon(OmtTestTile.Square(1000, 1000, 3000, 3000))
                .Build();
            using var ground = new FlatGroundGridProvider();
            var items = new NativeArray<OmtLineDrawItem>(new[]
            {
                new OmtLineDrawItem(0, new OmtLineWidth(8f, 2f), new Color32(255, 0, 0, 255), new float2(0.5f, 0.25f),
                    LineDrawFlags.None, 13f),
                new OmtLineDrawItem(1, new OmtLineWidth(4f), new Color32(0, 255, 0, 255), default, LineDrawFlags.PolygonOutline),
            }, Allocator.Persistent);
            try
            {
                var mesh = await OmtLineMesh.BuildAsync(
                    tile.GetLayer(0), items, Coord, GroundTestUtils.FlatGrid(ground, Coord), Frame, 1f, ct);
                Assert.That(mesh, Is.Not.Null);
                Assert.That(mesh.vertexBufferCount, Is.EqualTo(4), "within the WebGL limit of 4 vertex streams");
                var channels = new[] { (0, 2), (3, 4), (4, 4), (5, 2) };
                foreach (var (channel, dimension) in channels)
                {
                    var attribute = VertexAttribute.TexCoord0 + channel;
                    Assert.That(mesh.GetVertexAttributeDimension(attribute), Is.EqualTo(dimension), attribute.ToString());
                    Assert.That(mesh.GetVertexAttributeStream(attribute), Is.EqualTo(2), attribute.ToString());
                }
                Assert.That(mesh.HasVertexAttribute(VertexAttribute.TexCoord1), Is.False, "TEXCOORD1 is set by the shader");

                var uv0 = new System.Collections.Generic.List<Vector2>();
                var uv3 = new System.Collections.Generic.List<Vector4>();
                var uv4 = new System.Collections.Generic.List<Vector4>();
                var uv5 = new System.Collections.Generic.List<Vector2>();
                mesh.GetUVs(0, uv0);
                mesh.GetUVs(3, uv3);
                mesh.GetUVs(4, uv4);
                mesh.GetUVs(5, uv5);
                var positions = mesh.vertices;
                var colors = mesh.colors32;
                bool line = false, outline = false;
                float axisZ = float.NaN;
                for (int i = 0; i < positions.Length; i++)
                {
                    if (colors[i].r == 255)
                    {
                        line = true;
                        Assert.That(uv4[i], Is.EqualTo(new Vector4(8f, 2f, 0f, 0f)), "the item's OmtLineWidth");
                        Assert.That(new Vector2(uv3[i].z, uv3[i].w), Is.EqualTo(new Vector2(0.5f, 0.25f)), "dash");
                        Assert.That(uv5[i], Is.EqualTo(new Vector2(4f, 13f)), "built half width, min zoom");
                        Assert.That(uv0[i].x, Is.InRange(0f, 1f), "across");
                        // The line runs along X: the extrusion is across it (Z) and leads back to the axis.
                        Assert.That(uv3[i].x, Is.EqualTo(0f).Within(1e-4f));
                        Assert.That(Mathf.Abs(uv3[i].y), Is.LessThanOrEqualTo(1f + 1e-4f));
                        float z = positions[i].z - uv3[i].y * 4f;
                        if (float.IsNaN(axisZ)) axisZ = z;
                        Assert.That(z, Is.EqualTo(axisZ).Within(1e-2f), "every vertex resolves to the line axis");
                    }
                    if (colors[i].g == 255 && uv3[i].z == 0f && uv5[i].x == 2f) outline = true;
                }
                Assert.That(line, Is.True);
                Assert.That(outline, Is.True, "the polygon outline is emitted (solid, half width 2 m)");
                Object.Destroy(mesh);
            }
            finally
            {
                items.Dispose();
            }
        });

        [UnityTest]
        public IEnumerator SurfaceMesh_DrawItems_EmitOnlyListedFeaturesWithTheirColors() => OmtTestTile.Run(async ct =>
        {
            using var tile = new OmtTestTile("t")
                .Polygon(OmtTestTile.Square(100, 100, 1000, 1000))
                .Polygon(OmtTestTile.Square(2000, 2000, 3000, 3000))
                .Build();
            using var ground = new FlatGroundGridProvider();
            var color = new Color32(10, 20, 30, 255);
            var items = new NativeArray<SurfaceDrawItem>(new[] { new SurfaceDrawItem(1, color) }, Allocator.Persistent);
            try
            {
                var mesh = await AsyncGeometryWorker.BuildSurfaceMeshAsync(
                    tile.GetLayer(0), items, Coord, GroundTestUtils.FlatGrid(ground, Coord), Frame, 1f, ct);
                Assert.That(mesh, Is.Not.Null);
                foreach (var c in mesh.colors32) Assert.That(c, Is.EqualTo(color));
                Assert.That(mesh.HasVertexAttribute(VertexAttribute.TexCoord1), Is.False);
                Object.Destroy(mesh);
            }
            finally
            {
                items.Dispose();
            }
        });

        [Test]
        public void GroundAnchors_RejectBufferPoints()
        {
            using var ground = new FlatGroundGridProvider();
            var grid = GroundTestUtils.FlatGrid(ground, Coord);
            Assert.That(GroundAnchors.TryProjectPoint(new int2(2048, 2048), Coord, 4096, grid, Frame, out _, out var uv), Is.True);
            Assert.That(uv.x, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(uv.y, Is.EqualTo(0.5f).Within(1e-4f), "tile-local Y down maps to UV V up (center stays center)");
            Assert.That(GroundAnchors.TryProjectPoint(new int2(-10, 100), Coord, 4096, grid, Frame, out _, out _), Is.False);
            Assert.That(GroundAnchors.TryProjectPoint(new int2(100, 4096), Coord, 4096, grid, Frame, out _, out _), Is.False);
        }

        [Test]
        public void LabelLayout_DeclutersByTier_RejectsBufferPoints_AndRotatesLineLabels()
        {
            using var tile = new OmtTestTile("place")
                .Point(2000, 2000)        // 0: placed at the tile zoom
                .Point(2040, 2000)        // 1: overlaps 0 at the tile zoom, fits deeper (~5 px apart at tier 0)
                .Point(2000, 2000)        // 2: same position as 0: never fits
                .Point(-20, 1000)         // 3: in the buffer: rejected
                .Line(new[] { new int2(200, 3500), new int2(3800, 3500) }) // 4: line label
                .Build();

            var requests = new NativeArray<OmtLabelRequest>(5, Allocator.TempJob);
            for (int i = 0; i < 4; i++) requests[i] = OmtLabelRequest.Create(i, OmtLabelKind.Point, 0, Text, i);
            var lineRequest = OmtLabelRequest.Create(4, OmtLabelKind.Line, 0, Text, 4);
            lineRequest.Spacing = 1000f; // longer than the line: one label in the middle
            requests[4] = lineRequest;

            RunLayout(tile, requests, overzoomLevels: 5, (positions, vertices, indices, subMeshes) =>
            {
                Assert.That(positions.Length, Is.EqualTo(3 * QuadsPerLabel * 4), "labels 0, 1 and the line label");
                Assert.That(subMeshes.Length, Is.EqualTo(1));
                Assert.That(subMeshes[0].x, Is.EqualTo(1), "glyph texture slot");
                Assert.That(indices.Length, Is.EqualTo(3 * QuadsPerLabel * 6));

                const int vPerLabel = QuadsPerLabel * 4;
                Assert.That(vertices[0].Uv1.z, Is.Zero, "base tier is not camera gated");
                Assert.That(vertices[vPerLabel].Uv1.z, Is.Positive.And.LessThan(OmtZoom.MetersPerPixel(14)), "the overlapping label appears closer");
                Assert.That(vertices[2 * vPerLabel].Uv2.w, Is.EqualTo(1f), "line labels rotate along the line (kept upright)");
                Assert.That(math.length(vertices[2 * vPerLabel].Uv2.xyz), Is.EqualTo(1f).Within(1e-3f));
                Assert.That(positions[0].y, Is.EqualTo(2f).Within(1e-4f), "anchors are lifted above flat ground");
            });
        }

        [Test]
        public void LabelLayout_NormalTileHasOneGridAndNoCameraLimits()
        {
            using var tile = new OmtTestTile("place").Point(1000, 1000).Point(1040, 1000)
                .Line(new[] { new int2(1000, 3000), new int2(1150, 3000) }).Build();
            var requests = new NativeArray<OmtLabelRequest>(3, Allocator.TempJob);
            for (int i = 0; i < 3; i++)
                requests[i] = OmtLabelRequest.Create(i, i == 2 ? OmtLabelKind.Line : OmtLabelKind.Point, 0, Text, i);
            RunLayout(tile, requests, 0, (_, vertices, _, _) =>
            {
                Assert.That(vertices.Length, Is.EqualTo(QuadsPerLabel * 4), "overlap and short line rejected");
                Assert.That(vertices[0].Uv1.zw, Is.EqualTo(float2.zero));
            });
        }

        [Test]
        public void LabelLayout_RespectsStyleBoundsAndDoesNotReserveExpiredTiers()
        {
            using var tile = new OmtTestTile("place").Point(1000, 1000).Point(1000, 1000).Point(3000, 1000).Build();
            var requests = new NativeArray<OmtLabelRequest>(3, Allocator.TempJob);
            for (int i = 0; i < 3; i++) requests[i] = OmtLabelRequest.Create(i, OmtLabelKind.Point, i, Text, i);
            WithLayout(tile, requests, 5, job =>
            {
                using var occupancy = new NativeParallelMultiHashMap<int, float4>(64, Allocator.TempJob);
                job.Occupancy = occupancy;
                var early = job.Rules[0];
                var late = early;
                early.MaxZoom = 15f;
                job.Rules[0] = early;
                late.MinZoom = 15f;
                job.Rules[1] = late;
                late.MinZoom = 15.25f;
                job.Rules[2] = late;
                job.Run();
                var vertices = job.Vertices;
                const int stride = QuadsPerLabel * 4;
                Assert.That(vertices.Length, Is.EqualTo(3 * stride));
                Assert.That(vertices[0].Uv1.w, Is.EqualTo(OmtZoom.MetersPerPixel(15)));
                Assert.That(vertices[stride].Uv1.z, Is.EqualTo(OmtZoom.MetersPerPixel(15)));
                Assert.That(vertices[2 * stride].Uv1.z, Is.EqualTo(OmtZoom.MetersPerPixel(15.25)));
            });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ScheduledLayouts_ShareReservationsOnlyForTheSameTile(bool sameTile)
        {
            using var tile = new OmtTestTile("place").Point(2000, 2000).Build();
            var rootA = new GameObject("Tile A");
            var rootB = new GameObject("Tile B");
            var settings = ScriptableObject.CreateInstance<OmtTextSettings>();
            var request = new[] { OmtLabelRequest.Create(0, OmtLabelKind.Point, 0, Text, 0) };
            try
            {
                WithLayout(tile, new NativeArray<OmtLabelRequest>(request, Allocator.TempJob), 0, a =>
                {
                    WithLayout(tile, new NativeArray<OmtLabelRequest>(request, Allocator.TempJob), 0, b =>
                    {
                        var first = settings.Runtime.Placement.Schedule(rootA.transform, a);
                        try
                        {
                            var second = settings.Runtime.Placement.Schedule(sameTile ? rootA.transform : rootB.transform, b);
                            // Tear down the owner with both jobs scheduled. Each layout's outputs are still ours.
                            Object.DestroyImmediate(settings);
                            second.Complete();
                        }
                        finally { first.Complete(); }
                        Assert.That(a.Positions.Length, Is.GreaterThan(0));
                        Assert.That(b.Positions.Length, Is.EqualTo(sameTile ? 0 : a.Positions.Length));
                    });
                });
            }
            finally
            {
                if (settings != null) Object.DestroyImmediate(settings);
                Object.DestroyImmediate(rootB);
                Object.DestroyImmediate(rootA);
            }
        }

        // ---- label layout helpers -------------------------------------------

        private static readonly FixedString128Bytes Text = "AB AB";
        private const int QuadsPerLabel = 4; // "AB AB": four glyph quads, the space has none

        /// <summary>
        /// Runs <see cref="OmtLabelLayoutJob"/> over layer 0 of <paramref name="tile"/> with one 12 px text rule and
        /// fake glyphs for "A", "B" and space, then calls <paramref name="check"/> with the outputs. Disposes
        /// <paramref name="requests"/>.
        /// </summary>
        private static void RunLayout(GeoFoundry.Core.Mvt.NativeMvtTile tile, NativeArray<OmtLabelRequest> requests,
            int overzoomLevels,
            System.Action<NativeList<float3>, NativeList<OmtLabelVertex>, NativeList<int>, NativeList<int3>> check)
        {
            using var occupancy = new NativeParallelMultiHashMap<int, float4>(64, Allocator.TempJob);
            WithLayout(tile, requests, overzoomLevels, job =>
            {
                job.Occupancy = occupancy;
                job.Run();
                check(job.Positions, job.Vertices, job.Indices, job.SubMeshes);
            });
        }

        private static void WithLayout(GeoFoundry.Core.Mvt.NativeMvtTile tile, NativeArray<OmtLabelRequest> requests,
            int overzoomLevels, System.Action<OmtLabelLayoutJob> run)
        {
            using var ground = new FlatGroundGridProvider();
            var rules = new NativeArray<OmtLabelRuleData>(3, Allocator.TempJob);
            rules[0] = new OmtLabelRuleData
            {
                Size = 12f, Color = new Color32(0, 0, 0, 255), HaloWidth = 1f, MaxWidth = 8f, MinZoom = 0f, MaxZoom = 24f,
                Visible = true,
            };

            var glyphs = new NativeHashMap<int, OmtGlyphInfo>(4, Allocator.TempJob);
            var g = new OmtGlyphInfo { Uv = new float4(0, 0, 0.1f, 0.1f), Quad = new float4(0, 0, 0.5f, 0.7f), Advance = 0.6f, Slot = 1 };
            glyphs.TryAdd(OmtText.GlyphKey(OmtFontStyle.Regular, 'A'), g);
            glyphs.TryAdd(OmtText.GlyphKey(OmtFontStyle.Regular, 'B'), g);
            glyphs.TryAdd(OmtText.GlyphKey(OmtFontStyle.Regular, ' '), new OmtGlyphInfo { Advance = 0.25f, Slot = 0 });
            var metrics = new NativeArray<OmtFontMetrics>(3, Allocator.TempJob);
            metrics[0] = new OmtFontMetrics { LineHeight = 1.2f, Ascent = 0.9f, Descent = -0.3f, SpaceAdvance = 0.25f };
            var icons = new NativeArray<OmtIconInfo>(0, Allocator.TempJob);

            var positions = new NativeList<float3>(Allocator.TempJob);
            var vertices = new NativeList<OmtLabelVertex>(Allocator.TempJob);
            var colors = new NativeList<OmtLabelColors>(Allocator.TempJob);
            var indices = new NativeList<int>(Allocator.TempJob);
            var subMeshes = new NativeList<int3>(Allocator.TempJob);
            var bounds = new NativeArray<float3>(2, Allocator.TempJob);
            try
            {
                var layer = tile.GetLayer(0);
                run(new OmtLabelLayoutJob
                {
                    Requests = requests, Rules = rules, Glyphs = glyphs, Metrics = metrics, Icons = icons,
                    GeomTypes = layer.FeatureGeomTypesSlice, FeatureRingRange = layer.FeatureRingRangeSlice,
                    Rings = layer.Rings, RingPoints = layer.RingPoints, Coord = Coord, Extent = layer.Extent,
                    Grid = GroundTestUtils.FlatGrid(ground, Coord), LocalFrame = Frame, Lift = 2f,
                    OverzoomLevels = overzoomLevels, Padding = 2f,
                    Positions = positions, Vertices = vertices, Colors = colors,
                    Indices = indices, SubMeshes = subMeshes, Bounds = bounds, Occupy = true,
                });
            }
            finally
            {
                rules.Dispose(); requests.Dispose(); glyphs.Dispose(); metrics.Dispose(); icons.Dispose();
                positions.Dispose(); vertices.Dispose(); colors.Dispose();
                indices.Dispose(); subMeshes.Dispose(); bounds.Dispose();
            }
        }
    }
}
