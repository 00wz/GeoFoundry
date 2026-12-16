using System.Collections.Generic;
using GeoFoundry.Render.Layers;
using UnityEngine;

namespace GeoFoundry.OpenMapTiles
{
    /// <summary>Owns the glyph atlases and placement jobs for one lifetime of a text settings asset.</summary>
    internal sealed class OmtTextRuntime
    {
        internal readonly LabelRenderer Renderer;
        private readonly List<Material> _textMaterials = new();
        private OmtGlyphCache _glyphs;
        private Material _iconOverride;
        private readonly OmtTextSettings _settings;
        internal readonly OmtLabelPlacement Placement = new();
        internal bool Disposed { get; private set; }
        internal OmtGlyphCache Glyphs => _glyphs ??= _settings.CreateGlyphCache();

        internal OmtTextRuntime(OmtTextSettings settings)
        {
            _settings = settings;
            Renderer = new LabelRenderer(settings.FadeSeconds, settings.FadeOutBudgetBytes, ReleaseAtlases);
        }

        // Slot zero is the icon atlas; later slots are glyph atlases. RenderMesh submits submeshes
        // independently: sorting transparent draws with equal bounds must never cover a route number.
        internal Material GetSlotMaterial(int slot)
        {
            var icon = _settings.IconMaterial;
            if (slot == 0)
            {
                if (icon == null || icon.renderQueue < 5000) return icon;
                return _iconOverride ??= new Material(icon) { renderQueue = 4999, hideFlags = HideFlags.DontSave };
            }
            var text = _settings.TextMaterial;
            if (text == null || _glyphs == null || slot > _glyphs.Textures.Count) return null;
            while (_textMaterials.Count < slot) _textMaterials.Add(null);
            var material = _textMaterials[slot - 1];
            if (material == null)
            {
                material = new Material(text)
                {
                    name = $"{text.name} (atlas {slot - 1})",
                    mainTexture = _glyphs.Textures[slot - 1],
                    hideFlags = HideFlags.DontSave,
                };
                if (icon != null && material.renderQueue <= icon.renderQueue)
                    material.renderQueue = Mathf.Min(5000, icon.renderQueue + 1);
                _textMaterials[slot - 1] = material;
            }
            return material;
        }

        internal void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            Placement.Dispose();
            Renderer.Dispose();
        }

        private void ReleaseAtlases()
        {
            Destroy(_iconOverride);
            _iconOverride = null;
            foreach (var material in _textMaterials) Destroy(material);
            _textMaterials.Clear();
            _glyphs?.Dispose();
            _glyphs = null;
        }

        private static void Destroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
