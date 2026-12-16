using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace GeoFoundry.OpenMapTiles
{
    /// <summary>
    /// Shared label settings of the OpenMapTiles handlers: source fonts, the name language preference, label materials,
    /// the icon atlas and placement parameters. One asset is referenced by every label-producing handler, so they
    /// share one set of glyph atlases.
    /// </summary>
    /// <remarks>
    /// Glyphs are rasterized at runtime into dynamic SDF atlases (the engine's TextCore font engine) from the source fonts,
    /// so any script covered by the fonts (Latin, Cyrillic, Greek with the default Noto Sans) is supported. Complex
    /// shaping (Arabic joining, Indic scripts) and right-to-left reordering are not performed.
    /// </remarks>
    [CreateAssetMenu(menuName = "GeoFoundry/OpenMapTiles/Text Settings", fileName = "OmtTextSettings")]
    public sealed class OmtTextSettings : ScriptableObject
    {
        [Header("Fonts")]
        [Tooltip("Regular face (TTF/OTF with font data included).")]
        [SerializeField] private Font _regularFont;

        [Tooltip("Bold face; the regular face is used if empty.")]
        [SerializeField] private Font _boldFont;

        [Tooltip("Italic face; the regular face is used if empty.")]
        [SerializeField] private Font _italicFont;

        [Tooltip("Rasterization size of the SDF glyphs in points.")]
        [SerializeField, Range(16, 96)] private int _samplingSize = 42;

        [Tooltip("SDF padding in atlas pixels; limits the maximum halo width relative to the text size.")]
        [SerializeField, Range(2, 16)] private int _padding = 8;

        [Tooltip("Size of each glyph atlas texture.")]
        [SerializeField] private int _atlasSize = 2048;

        [Header("Names")]
        [Tooltip("Name attributes in order of preference, e.g. name:ru, name:en, name. The first non-empty one is shown.")]
        [SerializeField] private List<string> _nameKeys = new List<string> { "name:en", "name" };

        [Header("Rendering")]
        [Tooltip("Material for text (GeoFoundry/Label). Instances per glyph atlas are created at runtime.")]
        [SerializeField] private Material _textMaterial;

        [Tooltip("Material for icons (GeoFoundry/Label with the icon atlas as its texture).")]
        [SerializeField] private Material _iconMaterial;

        [Tooltip("Icon atlas.")]
        [SerializeField] private OmtIconAtlas _icons;

        [Tooltip("Global multiplier of label sizes.")]
        [SerializeField, Range(0.25f, 4f)] private float _scale = 1f;

        [Tooltip("Height of label anchors above the ground in meters.")]
        [SerializeField, Min(0)] private float _anchorLift = 3f;

        [Header("Tile transitions")]
        [Tooltip("Seconds for a full tile label transition in either direction. Zero switches instantly.")]
        [FormerlySerializedAs("_fadeInSeconds")]
        [SerializeField, Min(0)] private float _fadeSeconds = 0.2f;

        [Tooltip("Extra GPU mesh budget per map in MiB for finishing fades after eviction. Zero skips post-eviction fades.")]
        [SerializeField, Min(0)] private int _fadeOutBudgetMB = 4;

        internal float FadeSeconds => _fadeSeconds;
        internal long FadeOutBudgetBytes => _fadeOutBudgetMB * 1024L * 1024L;

        [Header("Placement")]
        [Tooltip("Maximum zoom of the vector tile source (14 for OpenMapTiles). Tiles of this zoom are viewed up close, " +
                 "so their labels are decluttered for several deeper display zooms.")]
        [SerializeField, Range(0, 22)] private int _sourceMaxZoom = 14;

        [Tooltip("Number of display zooms beyond the source maximum zoom for which labels are decluttered.")]
        [SerializeField, Range(0, 8)] private int _overzoomLevels = 5;

        [Tooltip("Padding around labels in collision tests, in screen pixels.")]
        [SerializeField, Range(0, 16)] private float _collisionPadding = 2f;

        // Keep the 1.0 public accessor and references in existing assets. Neither placement nor drawing reads it.
        [SerializeField, HideInInspector] private OmtTileScreenSize _tileScreenSize;
        [System.Obsolete("Label placement and transitions no longer use tile screen size.")]
        public OmtTileScreenSize TileScreenSize => _tileScreenSize;

        public IReadOnlyList<string> NameKeys => _nameKeys;
        public OmtIconAtlas Icons => _icons;
        public float Scale => _scale;
        public float AnchorLift => _anchorLift;
        public int SourceMaxZoom => _sourceMaxZoom;
        public int OverzoomLevels => _overzoomLevels;
        public float CollisionPadding => _collisionPadding;

        /// <summary>Gets whether text can be rendered (a regular font and a text material are assigned).</summary>
        public bool CanRenderText => _regularFont != null && _textMaterial != null;

        /// <summary>Gets whether icons can be rendered.</summary>
        public bool CanRenderIcons => _icons != null && _icons.Texture != null && _iconMaterial != null;

        internal Material IconMaterial => _iconMaterial;
        internal Material TextMaterial => _textMaterial;

        internal OmtGlyphCache CreateGlyphCache() =>
            new(_regularFont, _boldFont, _italicFont, _samplingSize, _padding, _atlasSize);

        private OmtTextRuntime _runtime;
        internal OmtTextRuntime Runtime => _runtime ??= new OmtTextRuntime(this);

        // Do not release in OnValidate: loaded tiles still reference these atlases.
        private void OnDisable()
        {
            var runtime = _runtime;
            _runtime = null;
            runtime?.Dispose();
        }
    }
}
