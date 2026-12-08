# GeoFoundry

A Unity package for building 3D maps from MVT vector tiles and DEM elevation data. What gets built from the data is decided by layer handlers, so the package is not tied to a particular tile schema: a complete set of built-in handlers covers all layers of the OpenMapTiles schema (surfaces, roads, buildings, boundaries, labels and icons), and other schemas get their own handlers. Heavy computation runs on Burst and the Job System, including in WebGL builds.

Local MVT and Terrarium DEM archives are available through PMTiles v3 sources;
see [local-pmtiles.md](local-pmtiles.md) for setup, data preparation and the included
development server. Web archives require HTTP Range; Unity's default Build and Run
server does not meet that requirement in the tested version.

> Status: in development. Working today: MVT and DEM tile loading, adaptive quadtree LOD with a memory budget, terrain elevation, the full OpenMapTiles layer set (surfaces, roads, buildings, boundaries, labels and icons), the camera and floating origin. See [CHANGELOG.md](../CHANGELOG.md) for the change history.

## Requirements

- **Unity and URP.** Tested on Unity 6000.4.8f1 and URP 17.4 — this is also the minimum version declared in
  `package.json`. The APIs used (`Awaitable`) require at least Unity 6, but earlier Unity 6 and URP 17 versions
  have not been tested; the package shaders are based on Lit from URP 17.4.
- **Web (WebGL)** — Unity 6.4 or newer: this is the first version where Burst and the Job System are officially
  supported on Web.
- **Input System** — only for the `MapCameraRig` camera. Without it the package still works; the
  `GeoFoundry.CameraControl` assembly is simply not compiled.
- **Map data** — use the included [Innsbruck sample](../Samples~/Innsbruck/README.md), supply an MVT PMTiles v3 archive
  (the default source mode), or use an HTTP tile service such as [Martin](https://github.com/maplibre/martin).
  The built-in handlers target OpenMapTiles.
- **Elevation data, optional** — a Terrarium PNG PMTiles archive, or a matching HTTP service such as
  [TiTiler](https://github.com/developmentseed/titiler). Without DEM the ground is flat. Local archives in WebGL
  require a [Range-capable host](local-pmtiles.md#web-server-requirements).

## Quickstart

For a configured regional map, [import and set up the Innsbruck sample](../Samples~/Innsbruck/README.md).
It includes its own editable presets and data. The steps below configure a map from scratch.

### 1. Install the package

Package Manager → **+** → **Add package from git URL**:

```
https://github.com/00wz/GeoFoundry.git?path=/Packages/com.00wz.geofoundry#v0.1.0
```

`#v0.1.0` pins the version. A local copy of the package can be added with **Add package from disk** → `package.json`.
Dependencies (Burst, Collections, Mathematics, URP — versions are listed in `package.json`) are installed automatically.

### 2. Allow HTTP (if your data URLs use http://)

Unity's HTTP transport follows `PlayerSettings.insecureHttpOption`. For HTTP archive URLs or remote tile
services in Editor/native builds (intranet, local network), choose one of:

- **Player Settings → Other Settings → Allow downloads over HTTP → Development Only** for development builds and Editor Play Mode.
- **Always Allowed** for an application that intentionally uses HTTP in release builds.

Otherwise Unity may report `Non-secure network connections disabled in Player Settings`. WebGL archive
fetches also follow browser HTTPS, mixed-content and CORS policies; Unity's setting does not override them.

### 3. Configure the Web target

For Web builds only:

1. `Project Settings → Player → Web → Other Settings → Native C/C++ Multithreading = Enabled`.
2. `Project Settings → Player → Web → Resolution and Presentation → WebGL Template = **Default**`. Host the build with COOP/COEP headers. For the default local PMTiles mode, use the [included Range server](local-pmtiles.md#included-development-server); Unity's Build and Run server sets the isolation headers but does not provide working PMTiles ranges in tested 6000.4.8f1. See [web-deployment.md](web-deployment.md) for production hosting.
3. `Project Settings → Player → Web → Publishing Settings → Memory Size`: Initial ~256 MB, Maximum 2032 MB.

`WebBuildValidator` logs a warning if threadsSupport is disabled or HTTP requests are blocked, and fails the build if the Burst package is missing or too old.

### 4. Create the config and the component

1. `Create → GeoFoundry → Config` — create a `GeoFoundryConfig` ScriptableObject. **Source Mode** defaults to **Local PMTiles**: supply `Assets/StreamingAssets/Maps/vector.pmtiles` and, for relief, `Maps/dem.pmtiles`, or change the archive paths in the Inspector. These default paths require your own archives; the imported Innsbruck sample has its own configured paths. To use services instead, select **Remote HTTP** and set `VectorTilesEndpointTemplate` (required, e.g. `http://host:3000/region/{z}/{x}/{y}`) and `DemTilesEndpointTemplate` (optional Terrarium PNG URL). Both sources use the selected mode; disable relief or leave the selected DEM field empty for flat ground. See [local-pmtiles.md](local-pmtiles.md) for archive preparation and platform details.
2. In the config, assign a terrain handler (required) and layer handlers (import Innsbruck for the OpenMapTiles presets) and adjust the loading and memory limits if needed.
3. Create an empty GameObject at the origin (no rotation or scale — tiles become its children), add the `GeoFoundry → Map Bootstrapper` component and assign the config to it. The camera is optional — `Camera.main` is used if none is set.

## Architecture (asmdef layers)

See [Runtime architecture](architecture.md) for a Mermaid dependency diagram, component responsibilities,
built-in implementations, extension points and bootstrapper wiring.

```
GeoFoundry.Core           ← public API: coordinates and floating origin, MVT model and parser, all contracts
GeoFoundry.TileIO         → Core                ← HTTP and PMTiles MVT/DEM sources, archive reader, Terrarium decoder
GeoFoundry.Geometry       → Core                ← Burst geometry jobs, triangulation, projection, mesh building
GeoFoundry.Ground         → Core                ← ground grids (from DEM or flat), terrain height
GeoFoundry.Render         → Core, Geometry, URP ← schema-independent handlers, URP shaders
GeoFoundry.OpenMapTiles   → Core, Geometry, Render ← OpenMapTiles handlers, labels and icons
GeoFoundry.Tiles          → Core, Ground        ← quadtree LOD, memory budget, tile lifecycle, debugging
GeoFoundry.CameraControl  → Core, Input System  ← MapCameraRig; compiled only if Input System is installed
GeoFoundry.Bootstrap      → Core, TileIO, Ground, Tiles ← GeoFoundryBootstrapper and GeoFoundryConfig
GeoFoundry.Editor         → Bootstrap           ← Config Inspector, Web build validator
```

Implementations depend only on Core and know little about each other. Implementation details (Burst jobs, budget,
caches, camera navigators) are `internal`.

## Extending

All extension points are contracts in `GeoFoundry.Core`; a reference to that assembly is enough for a custom
implementation.

| What | Contract | Namespace |
|---|---|---|
| Custom map layer | `ILayerHandler` / `LayerHandlerSO`, `ILayerHandlerInstance`, `LayerLoadContext` | `GeoFoundry.Core.Handlers` |
| Custom terrain | `ITerrainHandler` / `TerrainHandlerSO`, `ITerrainHandlerInstance`, `TerrainLoadContext` | `GeoFoundry.Core.Handlers` |
| Custom data source | `IVectorTileSource`, `IDemTileSource` | `GeoFoundry.Core.Sources` |
| Custom tile selection | `ITileSelector`, `ITilePrioritizer` | `GeoFoundry.Core.TileSelection` |
| Custom camera | `IMapCameraBinding` — the bootstrapper finds the component on the camera and binds it to the map | `GeoFoundry.Core` |

Custom terrain elevation is plugged in through an `IDemTileSource` height source; the ground grid provider
(`GroundGridProvider`) is an internal mechanism with two implementations and is not meant to be extended. A source
reports a tile it has no data for (oceans, areas outside the coverage) by returning an array that is not created
(`default`) rather than throwing: the ground uses the fallback height there, and nothing is logged. Exceptions are
for real failures, which are logged once per DEM tile. `HttpDemTileSource` treats HTTP 204 and 404 as missing data
(the `noDataStatuses` constructor parameter changes that). For
building geometry in your own handlers there are the `AsyncGeometryWorker` (`GeoFoundry.Geometry`; including the
ordered draw-list builders `BuildSurfaceMeshAsync(layer, SurfaceDrawItem[] …)` and `BuildLineMeshAsync`, and
`GroundAnchors` for placing objects on the ground) and `MeshHierarchyInstance` (`GeoFoundry.Render.Layers`) helpers.

A handler that needs geometry these builders do not produce writes its own Burst job from the same building blocks, as
the OpenMapTiles buildings and lines do: `NativeGroundProjector`, `NativeTriangleMath` (`GeoFoundry.Geometry.Projection`),
`NativeMvtPolygonHelpers`, `NativeMvtLineHelpers`, `NativePolygonTriangulator` and `MeshPacking` (`GeoFoundry.Geometry`).

Line meshes from `BuildLineMeshAsync` are ribbons of their real width in meters, with dashes in meters, for the
`GeoFoundry/Line Lit` shader; the OpenMapTiles transportation handler uses them by default. The other OpenMapTiles
line handlers build their own lines, whose width `GeoFoundry/OMT Line Lit` evaluates at the camera's pixel size (see
[Line widths](#line-widths)).

For another schema, write your own handlers on the model of the OpenMapTiles ones (see below);
`SurfacesLayerHandler` and `DefaultTerrainHandler` do not depend on the schema and can be reused as is. Surface and
building UVs are in meters: set the texture density with the material's Tiling.

## OpenMapTiles handlers

The package ships a complete set of handlers for the [OpenMapTiles](https://openmaptiles.org/schema/) 3.16 schema
(assembly `GeoFoundry.OpenMapTiles`, namespace `GeoFoundry.OpenMapTiles`), with ready-made presets in the Innsbruck sample. Every layer of the schema has a handler, and every attribute that carries rendering
information is read. The default look follows the official "OSM OpenMapTiles" style (colors, widths, casings, dashes,
icons, label fonts, zoom ranges, filters and draw order), never shows a class before the schema puts it into the
tiles, and every table is editable in the inspector of the handler asset. The audit of the defaults against the schema
and the style is in [omt-schema-audit.md](omt-schema-audit.md).

| Layer | Handler | Output |
|---|---|---|
| `water` | `OmtWaterHandler` | fills by `class`; `intermittent` color; `brunnel=tunnel` hidden/dimmed |
| `waterway` | `OmtWaterwayHandler` | ribbons by `class`; dashed `intermittent` and tunnels; bridges (aqueducts) with casing; names along lines |
| `landcover` | `OmtLandcoverHandler` | fills by `subclass` with `class` fallbacks; outlines |
| `landuse` | `OmtLanduseHandler` | fills by `class` (`subclass` matchable); outlines; optional `access=no` fade |
| `park` | `OmtParkHandler` | faint fill, outline band, names by `rank` |
| `boundary` | `OmtBoundaryHandler` | lines by `admin_level` (2–4 drawn); `disputed` dashed; `maritime` below country level hidden; worldview filter on `claimed_by`; `aboriginal_lands` outlines |
| `aeroway` | `OmtAerowayHandler` | area fills, runway/taxiway lines, `ref` labels |
| `transportation` | `OmtTransportationHandler` | casing + fill + overlay ribbons by `class`/`subclass`; tunnels, ground and bridges ordered by `layer`; links (`ramp`) narrower and from z11; faded rail `service` tracks; optional `service`, `surface`, `access`, `toll` tints; `indoor`, `level`; real-world (default) or style widths; oneway arrows; pedestrian/bridge/pier areas |
| `building` | `OmtBuildingHandler` | terrain-conforming extrusion by `render_height`/`render_min_height`, `colour` tint (hex or CSS color names, first of a list), `hide_3d`; heights and colors fade in from the z13 blocks |
| `water_name` | `OmtWaterNameHandler` | point labels by `class`, labels along lake center lines |
| `transportation_name` | `OmtTransportationNameHandler` | street names along lines, `ref` shields, junction labels |
| `place` | `OmtPlaceHandler` | names by `class` and `capital` (capital markers), placed by `rank`; states of rank 1–2; countries hidden by `iso_a2` |
| `housenumber` | `OmtHousenumberHandler` | house numbers |
| `poi` | `OmtPoiHandler` | icons by `subclass`/`class` with names, zoom-gated by class, placed by `rank`; `agg_stop`, `indoor`, `level` filters |
| `mountain_peak` | `OmtMountainPeakHandler` | icons of peaks, volcanoes and saddles with an `ele`, with name and elevation (m or ft by `customary_ft`); ridge/cliff lines |
| `aerodrome_label` | `OmtAerodromeLabelHandler` | markers of airports with an IATA code and their name (optionally the code or elevation) |

### Setup

Use `Presets/OpenMapTiles/` from the imported Innsbruck sample. It is the only
mutable preset template; tests validate that unimported template through temporary
isolated imports, leaving your customized copy untouched.
Assign the copied `Omt*` handlers and `Terrain` to `GeoFoundryConfig.LayerHandlers`
/ `TerrainHandler`. `OmtTextSettings` is shared by all label-producing handlers: it holds the fonts (Noto Sans
Regular/Bold/Italic are included), the name language preference (`name:en`, `name` by default; put e.g. `name:ru`
first for Russian names), the label and icon materials and the icon atlas (`OmtIconAtlas`, built from the style's
icons with `Tools~/omt-icons/build_atlas.py`).

`OmtTileScreenSize` is shared by `OmtTextSettings` and `OmtBuildingHandler`. Keep its `Max Pixels` equal to
`GeoFoundryConfig.Lod.MaxTileScreenSizePixels`: handlers cannot query the tile selection,
and label decluttering and the building fade depend on how large tiles appear on screen (see
[Widths and zooms](#widths-and-zooms)).

### Attribution

The Innsbruck scene includes visible map and terrain credits. For a custom scene,
add your own credits, for example `© OpenMapTiles © OpenStreetMap contributors`
in a corner of the screen.

### Rebuilding the icon atlas

`Tools~/omt-icons/build_atlas.py` rasterizes the SVG icons of the openmaptiles repository (`style/icons`) into
`omt-icons.png` + `omt-icons.json`. It needs Python 3 with Pillow and Inkscape 1.x:

```
python build_atlas.py <openmaptiles>/style/icons <package>/Presets/OpenMapTiles/Icons --inkscape <path to inkscape> --width 512
```

Icon names are the SVG file names without the extension; label rules refer to them (`{class}`/`{subclass}`
placeholders are replaced by the feature's values).

### Draw order

Draped layers use the depth-tested shaders `GeoFoundry/Surface Lit` (fills), `GeoFoundry/OMT Line Lit` (lines; adds
widths at the camera's pixel size and dashes) and `GeoFoundry/Line Lit` (real-width transportation lines): they test
against the terrain depth (`ZTest LEqual` with a small polygon offset) and do not write depth (`ZWrite Off`), so the
terrain hides layers behind hills regardless of their priority. The draped layers are coplanar with the terrain and
with each other (they are built on the same ground grid), so the material's Sorting Priority (`_QueueOffset`) decides
which layer covers which. The preset materials follow `OmtDrawOrder`; a handler logs a warning in the inspector if an
assigned material deviates from it:

| Priority | Mesh | Priority | Mesh |
|---|---|---|---|
| −50 | terrain | −38 | aeroway lines |
| −48 | landuse fill | −36 | landuse outline |
| −47 | aeroway fill | −32 | transportation areas |
| −46 / −45 | landcover fill / outline | −30 | transportation lines |
| −44 | waterway | −28 | waterway bridges |
| −43 | park fill | −27 | mountain lines |
| −42 | water | −26 | boundary |
| −40 | park outline | 0 | buildings |

As in the style, land use and aeroway areas lie below the land cover, so a park or grass inside a residential area
stays visible; waterway lines lie below the water polygons (a river line is covered by its riverbank); park outlines,
aeroway lines and land use outlines lie above the water. Inside one mesh the order of the features is the draw order (casings below fills, tunnels below ground
roads below bridges). Colors come from the style tables as vertex colors, so the preset materials have a white base
color. The alpha of a color is the style's fill or line opacity: both draped shaders blend by the vertex alpha
(staying in the opaque queue, where the Sorting Priority orders them), so semi-transparent fills such as the park
tint or intermittent water show the layers below. In the deferred path they blend into the GBuffer like URP's GBuffer
decals: always for the line shaders, and for `GeoFoundry/Surface Lit` when the material's **Deferred Blend** is on
(all layer presets). The terrain writes the whole GBuffer as any opaque object.

The terrain is required: it is the occlusion base of the draped layers and must render before them (priority −50)
with an opaque depth-writing shader; `DefaultTerrain` uses URP Lit. The bootstrapper does not start without a terrain
handler, and a tile that builds no terrain fails rather than rendering a groundless stack.

### Widths and zooms

Scene units are Web Mercator meters. Style sizes are screen pixels, and zooms are display zooms (the MapLibre
convention, where the world is `512 · 2^zoom` pixels wide).

<a id="line-widths"></a>Line widths are evaluated by the `GeoFoundry/OMT Line Lit` shader every frame, as in MapLibre
and Mapbox: a real ground width (converted to Mercator meters at the tile's latitude), but at least a minimum width in
screen pixels at the camera's pixel size (`OmtLineWidth`), plus the casing border on each side. The pixel size is the
one at the center of the view, computed in the shader from the camera matrices and measured to the height of each
vertex, so on flat ground a line has the same world width on every tile whatever its zoom, including the coarse tiles shown close up while the detailed ones load, and
perspective thins distant lines. Up close the real widths win; from afar the minimum pixels keep lines visible. A
line rule's `MinZoom` (and its casing's `CasingMinZoom`) is a display zoom: the shader fades the line in over half a
zoom as the camera reaches it. Lines are not filtered by the tile zoom, so a rule deeper than the deepest zoom of the
source still shows on that source's tiles viewed up close. A fill rule's `MinZoom` is a tile zoom (the surface shader
has no fade): below it the polygon falls through to the next matching rule, and a rule deeper than the source is never
drawn. The ribbons are built and draped onto the ground at the tile's pixel size; the shader resizes them along the
ribbon and follows the ground's tangent plane.

A rule's width is `max(WidthMeters / metersPerPixel, MinWidthPixels)`. The defaults were fitted to the style's widths
over zooms 12–16 at Moscow's latitude.

By default the transportation handler draws its lines at their real ground width only (Width Mode Real World): the
rules' `WidthMeters` and casing meters, without the pixel minimums and the zoom fade, built by `BuildLineMeshAsync`
and drawn with `GeoFoundry/Line Lit` (preset material `OmtTransportationRealWidth`). Thin lines become sub-pixel from
afar. Lines the style sizes in pixels only (paths, tracks, ferries) use the rule's `RealWidthMeters` (defaults: 2 m
paths, 3 m tracks, 5 m ferries); casings without a border in meters are not drawn. Width Mode Style draws them as
described above, with `GeoFoundry/OMT Line Lit` (preset material `OmtTransportation`).

Labels are screen-space. The tile selection shows a tile of zoom `Z` while it is between `S / 2` and `S` pixels wide
(`S` is `Lod.MaxTileScreenSizePixels`, mirrored in `OmtTileScreenSize.MaxPixels`), that is at display zooms
`Z + log2(S / 1024)` to `Z + log2(S / 512)`. Labels are decluttered per tile on display-zoom tiers covering that
range (plus one lower tier for the far side of tiles under a tilted camera), and, because OpenMapTiles tiles end at zoom 14 and are viewed much closer, down to
`OmtTextSettings.SourceMaxZoom + OverzoomLevels` on tiles of that zoom: each label gets the zoom from which it does
not collide with more important labels, and the `GeoFoundry/Label` shader fades it in from that zoom as the camera
approaches.

Labels behind hills and buildings are hidden; the anchor is pulled toward the camera by the material's `Depth Pull`,
so labels of POIs inside buildings stay visible. The label materials' `Occlusion` selects how:

- `Depth Texture` (default): as MapLibre does on terrain, the shader tests the anchor alone against the camera depth
  texture and fades the whole label when it is hidden, so the ground and buildings never cut a label. Needs **Depth
  Texture** enabled in the URP asset (or on the camera); on WebGL it costs a depth copy per frame. Cameras without the
  depth texture fall back to `Depth Buffer`.
- `Depth Buffer`: the whole label gets the depth of the pulled anchor and is depth-tested per pixel, with no extra
  cost, but under a tilted camera the ground or a building in front can cut off part of a label.

Zooms follow the OpenMapTiles schema (3.16): the minimum zoom of a fill, line or label rule is never below the tile
zoom from which the schema puts its class into the tiles; otherwise the zoom is the style's. Labels thus fade in with
the zoom instead of popping up with the tile that first carries them. The schema's `rank` is the order within each zoom's label grid (the same POI may be
rank 1 at z13 and 5 at z14), so only the global ranks (up to 10 in `place`: countries, states, major cities) order
the labels; equal priorities are resolved by the label text, so tiles of different zooms pick the same winners.

### Buildings

The schema sends merged building blocks without heights or colors at zoom 13 and individual buildings with them from
zoom 14. With **Fade In Detail** the `GeoFoundry/OMT Building Lit` shader fades the heights and colors in from the look of
the blocks (`Default Height`, `Default Color`) as the camera approaches, starting from the zoom at which the
`Detail Zoom` tiles appear, so the tiles do not change their look at once.

### Limitations

- `OmtTileScreenSize.MaxPixels` is not synchronized with the LOD settings. If it is lower than
  `Lod.MaxTileScreenSizePixels`, tiles show fewer labels than would fit; if it is more than about twice as high,
  labels fade in only shortly before their tile is replaced (they flicker as the camera moves); the building fade starts
  off the zoom at which the tiles switch. It is read when a tile is built: after changing both values at runtime, loaded
  tiles keep the old values until they are unloaded.
- Line ribbons resized by the shader follow the ground's tangent plane at each vertex, not the terrain between the
  vertices; on sharp terrain breaks far away the widened edge can be off by about a pixel. Distant lines thinner than
  a pixel are not widened (Mapbox's "dilute"); use MSAA or TAA against shimmering. Lines cast no shadows.
- The schema sends different labels at different zooms by design (z14 carries far more POIs, short street names
  and house numbers than z13), and tiles switch instantly: a label that exists on only one of two zoom levels appears
  or disappears with its tile. There is no time-based cross-fade between tiles.
- Label layouts sharing the same text settings reserve space within each tile in scheduling order.
  When labels from different layers overlap, the layer ready to place its labels first can claim the space.
  House numbers check existing reservations and leave space available to subsequent layers.
  Collisions across tile borders are not resolved. Duplicates from the
  tile buffer are removed (only points inside the tile extent are labeled). A label takes space only from the zoom
  at which it becomes visible.
- Text is laid out without complex shaping (Arabic joining, Indic scripts) or right-to-left reordering; scripts
  covered by the fonts (Latin, Cyrillic, Greek with Noto Sans) render correctly.
- Fill patterns of the style (forest leaves, wetland reeds, military hatching, cemetery and quarry patterns) are not
  reproduced; where the style colors a fill only under its pattern (bright yellow marsh), the class color is used.
- One value per rule: zoom-interpolated colors, widths, opacities and text sizes of the style are not reproduced
  (fills and lines use one color, labels the text size at zoom 14). Below zoom 12 lines keep their minimum width and are
  thicker than in the style. The maximum zoom of fills and their opacity ramps are not reproduced.
- `line-offset` (outlines drawn inside the area) is not reproduced.
- Text shown later than its icon (`text-field` zoom stops: airports from 8 with names from 11, peaks from 7 with names
  from 12, the city dot below 7, the capital star below 8) is not reproduced: labels start at the text zoom, and the
  capital star stays at all zooms. `text-variable-anchor`, `text-offset`, `text-line-height`, `icon-text-fit-padding`,
  icon halos and icon opacity, and the −90° rotated, faded arrows of `Oneway opposite` are not reproduced.
- The building fade covers heights and colors, not the footprints: the merged blocks of zoom 13 still switch to the
  individual buildings with the tile. It follows the camera's zoom, not the load time: a tile that finishes loading
  after the camera has passed the start zoom appears partly faded in. The `MotionVectors` pass draws the buildings at
  their own heights.
- In the deferred path a semi-transparent pixel keeps the smoothness, occlusion and material flags of the surface
  below (they are stored in the GBuffer alpha channels, which carry the coverage), as with URP's GBuffer decals; the
  presets use the same values on all draped materials. A custom semi-transparent draped shader must blend the same
  way to work in deferred (Shader Graph cannot; its transparent materials render forward-only).
- Overlapping features of one semi-transparent mesh blend twice where they overlap (as in MapLibre fills).
- Country names on either side of a border (`boundary.adm0_l`/`adm0_r`) and the `route_2..6_*` concurrencies of
  `transportation_name` are not drawn.


## Diagnostics

To tune the tile budget (`Gpu Budget MB`, `Heap Budget MB`, `Max Concurrent Loads`) and the level of detail
(`MaxTileScreenSizePixels`) — all of them in the config — enable **Debug → Draw Debug Overlay** on the
bootstrapper. Tile frames and a statistics panel appear in the Scene view. The overlay works only in the Editor and
is off by default.

### Frame colors

| Color | Tile |
|---|---|
| Green | rendered |
| Yellow | loading, or queued for a free load slot |
| Red | empty: needed, but has no content because the load failed (the reason is in the log and in the `TileLoadFailed` event) |
| Cyan | admitted by the budget and in memory, but not rendered (for example, outside the view) |
| Magenta | denied by the budget — a hole is shown in its place |
| Gray | not selected: warm cache or cancelling build |

### Panel

- **Tiles** — rendered / empty (failed loads) / loaded; in parentheses, the warm cache: tiles that are loaded but
  not currently needed. They are evicted first when memory runs short.
- **Loads** — running + cancelling / slots (`Max Concurrent Loads`), and `queued`: admitted tiles waiting for a
  slot. A cancelling build holds its slot until the cancellation completes. If the queue keeps growing, tiles
  cannot keep up with the camera: add slots or raise `MaxTileScreenSizePixels`.
- **Budget** — admitted / denied by the budget. `limit reached` means the desired set did not fit: the farthest
  tiles are denied and holes are shown in their place.
- **GPU**, **Heap** — memory of resident tiles (loaded and building) against the pool limit, and the part of it
  that is still `in flight` (building). The budget is soft: a percentage slightly above 100 is normal — it allows one boundary
  tile plus the tiles in flight.
- **Ground grids** — shared ground grids. They are not counted in the budget, but on WebGL they live in the same
  heap.

### Custom HUD

The same data is available from code, including in player builds: `GeoFoundryBootstrapper.Manager.GetDebugSnapshot(list)`
returns the state of every tile (`TileDebugInfo`), `TileDebugSummary.From(list)` returns aggregates,
`Manager.Budget` and `Manager.MaxConcurrentLoads` return the limits, and `GeoFoundryBootstrapper.GroundGridMemoryBytes`
returns the ground grid memory. The snapshot is built only on request, in O(tiles): poll it every few frames
rather than every frame.

### Failed loads

The `GeoFoundryBootstrapper.TileLoadFailed` event (or `TileLifecycleManager.TileLoadFailed` with a custom
bootstrap) reports every failed tile load with the tile coordinates and the exception. A source failure arrives as
a `TileSourceException` (`GeoFoundry.Core.Sources`) in the source's own subclass: the HTTP sources throw
`TileDownloadException` (`GeoFoundry.TileIO.Net`), whose `Url` and `HttpStatus` tell, for example, "no data" (404)
apart from a server or network failure. Any other exception is a bug rather than a source failure. A cancelled tile
is not reported as a failure. The event is a notification only: what happens to the tile next is up
to the selector — `TileQuadtreeTraversal` shows a hole in its place and does not retry the load while the tile is
needed for coverage; once the tile is no longer needed, the failure is forgotten and the next request for that tile
loads it again.

```csharp
bootstrapper.TileLoadFailed += (coord, error) =>
{
    if (error is TileDownloadException { HttpStatus: 404 }) return; // no data for this tile, which is expected
    Debug.LogWarning($"Tile {coord} failed to load: {error.Message}");
};
```

## Running tests

`Window → General → Test Runner` → EditMode/PlayMode → Run All.

The tests do not access external networks: the downloader is tested against a local HTTP server (`LoopbackHttpServer`), everything else against test doubles of the sources.
