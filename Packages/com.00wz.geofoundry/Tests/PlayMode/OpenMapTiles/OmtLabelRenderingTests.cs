#if UNITY_EDITOR
using System.Collections;
using System.Threading;
using GeoFoundry.Core.Coordinates;
using GeoFoundry.Core.Ground;
using GeoFoundry.Core.Handlers;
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
    /// <summary>Actual camera output: mesh and submesh counts alone cannot detect an invisible label.</summary>
    public sealed class OmtLabelRenderingTests
    {
        private static readonly TileCoord Child = new(14, 9903, 5145);
        private static readonly TileCoord Parent = new(13, 4951, 2572);
        private SamplePresetAssets _presets;
        private OmtTextSettings _settings;
        private GameObject _map;
        private UnityEngine.Camera _camera;
        private RenderTexture _target;
        private Texture2D _pixels;

        [OneTimeSetUp] public void Import() => _presets = new SamplePresetAssets();
        [OneTimeTearDown] public void Unload() => _presets?.Dispose();

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphics device.");
            _settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<OmtTextSettings>(_presets.Root + "/OmtTextSettings.asset"));
            using var serialized = new SerializedObject(_settings);
            // Hold sampled partial opacity almost constant even on a slow CI frame.
            serialized.FindProperty("_fadeSeconds").floatValue = 10000f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _map = new GameObject("Map");
            _camera = new GameObject("Labels").AddComponent<UnityEngine.Camera>();
            _camera.transform.SetParent(_map.transform, false);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.fieldOfView = 60f;
            _camera.farClipPlane = 5000f;
            _target = new RenderTexture(256, 256, 24);
            _camera.targetTexture = _target;
            _pixels = new Texture2D(40, 32, TextureFormat.RGBA32, false);
            SetZoom(16f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_camera != null) _camera.targetTexture = null;
            Object.DestroyImmediate(_map);
            if (_settings != null) Object.DestroyImmediate(_settings);
            Object.DestroyImmediate(_target);
            Object.DestroyImmediate(_pixels);
        }

        private void SetZoom(float zoom)
        {
            float height = OmtZoom.MetersPerPixel(zoom) * 128f / Mathf.Tan(Mathf.PI / 6f) + _settings.AnchorLift;
            _camera.transform.SetPositionAndRotation(new Vector3(0, height, 0), Quaternion.Euler(90, 0, 0));
        }

        private async Awaitable<LabelMeshInstance> Build(string handlerName, OmtTestTile builder, TileCoord coord,
            CancellationToken ct, bool active = true)
        {
            var handler = Object.Instantiate(AssetDatabase.LoadAssetAtPath<OmtLayerHandler>(_presets.Root + "/" + handlerName + ".asset"));
            try
            {
                using var serialized = new SerializedObject(handler);
                serialized.FindProperty("_text").objectReferenceValue = _settings;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var root = new GameObject("Tile");
                root.transform.SetParent(_map.transform, false);
                using var tile = builder.Build();
                using var ground = new FlatGroundGridProvider();
                var grid = GroundTestUtils.FlatGrid(ground, coord);
                var grids = new TileGroundGrids(grid, default, default, default, default, default, default, default, default);
                var ctx = new LayerLoadContext(tile.GetLayer(0), coord, root.transform, new MercatorPivot(coord.CenterMeters()), grids, ct);
                var labels = (LabelMeshInstance)await handler.OnLayerLoadedAsync(ctx);
                labels.OnOriginShifted(new MercatorPivot(Child.CenterMeters()));
                labels.OnActiveChanged(active);
                if (active) labels.Batch.Advance(1f, 1f);
                root.SetActive(false); // The disabled hierarchy cannot be the source of any pixels.
                return labels;
            }
            finally { Object.DestroyImmediate(handler); }
        }

        private Color32[] ReadCenter()
        {
            Assert.That(_target.IsCreated(), Is.True);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = _target;
                _pixels.ReadPixels(new Rect(108, 112, 40, 32), 0, 0, false);
                return _pixels.GetPixels32();
            }
            finally { RenderTexture.active = previous; }
        }

        private async Awaitable<int> Brightness(CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            await Awaitable.NextFrameAsync(ct);
            int sum = 0;
            foreach (var p in ReadCenter()) sum += p.r + p.g + p.b;
            return sum;
        }

        [UnityTest]
        public IEnumerator CameraSeesFadingTextOutsideDisabledTile() => OmtTestTile.Run(async ct =>
        {
            using var labels = await Build("OmtPlace", new OmtTestTile("place")
                .Point(2048, 2048, ("class", "town"), ("name", "Town"), ("rank", 1)), Child, ct);
            int full = await Brightness(ct);
            Assert.That(full, Is.Positive);
            labels.OnActiveChanged(false);
            labels.Batch.Advance(0.75f, 1f);
            Assert.That(await Brightness(ct), Is.GreaterThan(0).And.LessThan(full));
            Assert.That(labels.Batch.Phase, Is.LessThan(0.25f), "frame callback advances phase");
            labels.Batch.Advance(1f, 1f);
            Assert.That(await Brightness(ct), Is.Zero);
            Assert.That(labels.Map.DrawingCount, Is.Zero);
            labels.OnActiveChanged(true);
            labels.Batch.Advance(1f, 1f);
            Assert.That(await Brightness(ct), Is.EqualTo(full), "a dormant mesh can be shown again");
        });

        [UnityTest]
        public IEnumerator RouteNumberDrawsAboveShield() => OmtTestTile.Run(async ct =>
        {
            int originalQueue = _settings.TextMaterial.renderQueue;
            using var labels = await Build("OmtTransportationName", new OmtTestTile("transportation_name")
                .Line(new[] { new int2(1000, 2048), new int2(3096, 2048) }, ("class", "secondary"), ("ref", "B171")), Child, ct);
            var materials = labels.Batch.Materials;
            Assert.That(materials[1].renderQueue, Is.GreaterThan(materials[0].renderQueue));
            Assert.That(_settings.TextMaterial.renderQueue, Is.EqualTo(originalQueue), "shared material unchanged");
            await Brightness(ct);
            var pixels = ReadCenter();
            // Only inspect the center: the dark border cannot stand in for the digits.
            int ink = 0, background = 0;
            for (int y = 12; y < 20; ++y)
            for (int x = 8; x < 32; ++x)
            {
                var p = pixels[y * 40 + x];
                if (p.g > 200) ++background;
                if (p.g > 0 && p.g < 170) ++ink;
            }
            Assert.That(background, Is.GreaterThan(50), "light shield interior");
            Assert.That(ink, Is.GreaterThan(10), "dark route number");
        });

        [UnityTest]
        public IEnumerator SharedNameStaysVisibleBeforeCoarsening() => OmtTestTile.Run(async ct =>
        {
            // A higher-priority neighbour exists only on the child. Moving the camera past the old
            // prediction must not fade the name while this tile is still active.
            using var child = await Build("OmtPlace", new OmtTestTile("place")
                .Point(2048, 2048, ("class", "village"), ("name", "Test"), ("rank", 1))
                .Point(1664, 2048, ("class", "town"), ("name", "Town"), ("rank", 1)), Child, ct);
            SetZoom(14.3f);
            int full = await Brightness(ct);
            Assert.That(full, Is.Positive);
            foreach (float zoom in new[] { 14.125f, 14f, 13.98f, 13.966f, 13.75f })
            {
                SetZoom(zoom);
                int value = await Brightness(ct);
                Assert.That(child.Batch.Phase, Is.EqualTo(1f));
                Assert.That(value, Is.GreaterThan(full * 0.95f), $"child at {zoom}: {value}/{full}");
            }
            child.Dispose();
            using var parent = await Build("OmtPlace", new OmtTestTile("place")
                .Point(3072, 3072, ("class", "village"), ("name", "Test"), ("rank", 1)), Parent, ct);
            Assert.That(await Brightness(ct), Is.GreaterThan(full * 0.95f), "same anchor on parent");
        });

        [UnityTest]
        public IEnumerator SharedNameKeepsContrastThroughoutReplacement() => OmtTestTile.Run(async ct =>
        {
            _camera.backgroundColor = Color.white;
            SetZoom(14f);
            using var child = await Build("OmtPlace", new OmtTestTile("place")
                .Point(2048, 2048, ("class", "village"), ("name", "Test"), ("rank", 1)), Child, ct);
            using var parent = await Build("OmtPlace", new OmtTestTile("place")
                .Point(3072, 3072, ("class", "village"), ("name", "Test"), ("rank", 1)), Parent, ct, active: false);
            const int white = 40 * 32 * 3 * 255;
            int reference = white - await Brightness(ct);
            Assert.That(reference, Is.GreaterThan(10000));
            child.OnActiveChanged(false);
            parent.OnActiveChanged(true);
            for (int step = 1; step <= 8; ++step)
            {
                child.Batch.Advance(0.125f, 1f);
                parent.Batch.Advance(0.125f, 1f);
                int contrast = white - await Brightness(ct);
                Debug.Log($"Label handoff {step}/8: contrast {contrast}, reference {reference}");
                Assert.That(contrast, Is.EqualTo(reference).Within(reference * 0.03), $"step {step}/8");
            }

            // Reverse mid-transition, then evict the outgoing tile. It must keep its phase and mesh.
            parent.OnActiveChanged(false);
            child.OnActiveChanged(true);
            parent.Batch.Advance(0.375f, 1f);
            child.Batch.Advance(0.375f, 1f);
            Assert.That(white - await Brightness(ct), Is.EqualTo(reference).Within(reference * 0.03));
            child.OnActiveChanged(false);
            parent.OnActiveChanged(true);
            var outgoing = child.Batch;
            child.Dispose();
            Assert.That(outgoing.Retired, Is.True);
            outgoing.Advance(0.125f, 1f);
            parent.Batch.Advance(0.125f, 1f);
            Assert.That(white - await Brightness(ct), Is.EqualTo(reference).Within(reference * 0.03));
        });

        [UnityTest]
        public IEnumerator CoarseCityStaysVisibleWhileWaitingForItsReplacement() => OmtTestTile.Run(async ct =>
        {
            // MaxZoom = 14 limits the source tile, not the camera. The selector can hold a Z13 tile
            // well after the camera passes Z14, e.g. while its children are still loading.
            SetZoom(13.5f);
            using var city = await Build("OmtPlace", new OmtTestTile("place")
                .Point(3072, 3072, ("class", "city"), ("name", "City"), ("rank", 1)), Parent, ct);
            int reference = await Brightness(ct);
            Assert.That(reference, Is.Positive);
            SetZoom(15f);
            Assert.That(await Brightness(ct), Is.EqualTo(reference).Within(reference * 0.02));
            city.Dispose();
            Assert.That(await Brightness(ct), Is.Zero, "direct disposal of an active layer stops submissions");
        });

        [UnityTest]
        public IEnumerator OverzoomShowsHouseNumbersWithoutFadingAtTheThreshold() => OmtTestTile.Run(async ct =>
        {
            using var house = await Build("OmtHousenumber", new OmtTestTile("housenumber")
                .Point(2048, 2048, ("housenumber", "123")), Child, ct);
            SetZoom(16.99f);
            Assert.That(await Brightness(ct), Is.Zero);
            SetZoom(17.01f);
            int shown = await Brightness(ct);
            Assert.That(shown, Is.Positive);
            SetZoom(18f);
            Assert.That(await Brightness(ct), Is.EqualTo(shown).Within(shown * 0.02));
        });

        [UnityTest]
        public IEnumerator DisposeAfterSubmissionKeepsOnlyTheQueuedFrame() => OmtTestTile.Run(async ct =>
        {
            using var serialized = new SerializedObject(_settings);
            serialized.FindProperty("_fadeOutBudgetMB").intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            using var labels = await Build("OmtPlace", new OmtTestTile("place")
                .Point(2048, 2048, ("class", "town"), ("name", "Town"), ("rank", 1)), Child, ct);
            var renderer = labels.Map;
            var mesh = labels.Batch.Mesh;
            var material = labels.Batch.Materials[0];
            var atlas = material.mainTexture;
            renderer.Render(1f);
            labels.OnActiveChanged(false);
            labels.Dispose();
            Assert.That(renderer.Empty, Is.True);
            Assert.That(renderer.RetiredBytes, Is.Zero);
            Object.DestroyImmediate(_settings);
            await Awaitable.NextFrameAsync(ct);
            Assert.That(System.Array.Exists(ReadCenter(), p => p.g > 0), Is.True, "already submitted frame");
            Assert.That(await Brightness(ct), Is.Zero);
            Assert.That(mesh == null && material == null && atlas == null, Is.True, "native objects destroyed after last draw");
        });
    }
}
#endif
