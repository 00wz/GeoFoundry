using System.Collections.Generic;
using UnityEngine;

namespace GeoFoundry.OpenMapTiles
{
    /// <summary>GeoFoundry text and marker defaults. Lower priorities reserve label space first.</summary>
    public static class OmtLabelDefaults
    {
        private static readonly Color Ink = new Color32(39, 43, 48, 255);
        private static readonly Color Muted = new Color32(111, 115, 120, 255);
        private static readonly Color Region = new Color32(125, 86, 126, 255);
        private static readonly Color Water = new Color32(70, 123, 173, 255);
        private static readonly Color Rail = new Color32(70, 83, 163, 255);
        private static readonly Color Travel = new Color32(24, 94, 206, 255);
        private static readonly Color Flight = new Color32(93, 65, 155, 255);
        private static readonly Color Earth = new Color32(117, 79, 24, 255);
        private static readonly Color Forest = new Color32(29, 128, 52, 255);
        private static readonly Color Retail = new Color32(151, 53, 141, 255);
        private static readonly Color Health = new Color32(174, 33, 48, 255);
        private static readonly Color Halo = new Color32(255, 255, 255, 216);

        private static OmtLabelRule Text(string key, float zoom, float size, Color color,
            int priority, string sub = "") =>
            new OmtLabelRule(key, sub, size, color, zoom, priority).WithHalo(Halo, 1f);

        public static List<OmtLabelRule> Place()
        {
            var labels = new List<OmtLabelRule>
            {
                Text("continent", 0, 15, Ink, 0).WithFont(OmtFontStyle.Bold, OmtTextTransform.Uppercase).WithMaxZoom(4),
                Text("country", 2, 17, new Color32(63, 45, 80, 255), 1)
                    .WithFont(OmtFontStyle.Bold).WithWrap(7).WithMaxZoom(12),
                Text("city", 3, 18, Ink, 2, "2").WithFont(OmtFontStyle.Bold)
                    .WithIcon("place-capital-8", OmtTextAnchor.Bottom).WithMaxZoom(15),
                Text("city", 4, 14.5f, Ink, 3).WithFont(OmtFontStyle.Bold)
                    .WithIcon("", OmtTextAnchor.Bottom).WithMaxZoom(14),
                Text("town", 7, 13.5f, Ink, 5).WithFont(OmtFontStyle.Bold).WithIcon("", OmtTextAnchor.Bottom),
                Text("village", 8, 13.5f, Ink, 6).WithFont(OmtFontStyle.Bold),
                Text("aboriginal_lands", 8, 13, Muted, 8).WithFont(OmtFontStyle.Italic)
            };
            foreach (string key in new[] { "province", "state" })
                labels.Add(Text(key, 4, 14, Region, 4).WithMaxRank(2).WithMaxZoom(12));

            foreach (string key in new[] { "island", "suburb", "hamlet", "borough", "quarter",
                         "neighbourhood", "isolated_dwelling", "" })
            {
                int zoom = key switch
                {
                    "island" => 8,
                    "suburb" or "hamlet" or "borough" => 11,
                    _ => 14
                };
                labels.Add(Text(key, zoom, 13.5f, Muted, zoom < 14 ? 7 : 8)
                    .WithFont(OmtFontStyle.Bold).WithWrap(10).WithHalo(Color.white, 1.3f));
            }
            return labels;
        }

        public static List<OmtLabelRule> Poi()
        {
            var labels = new List<OmtLabelRule>();
            // The handler tries the class when a subclass has no sprite. Use explicit keys for
            // symbols whose atlas names differ from both MVT attributes.
            void Marker(string key, string sub, string icon, Color color, int zoom, int priority)
            {
                labels.Add(Text(key, zoom, 10.75f, color, priority, sub)
                    .WithFont(OmtFontStyle.Bold).WithWrap(12).WithIcon(icon));
            }

            Marker("railway", "tram_stop", "square_train", Rail, 14, 1);
            Marker("railway", "subway", "square_train", Rail, 14, 1);
            Marker("railway", "", "square_train", Rail, 12, 1);
            Marker("ferry_terminal", "", "ferry", Flight, 15, 2);
            Marker("bus", "bus_stop", "bus_stop.12", Travel, 17, 3);
            Marker("bus", "", "bus_station", Travel, 17, 3);
            Marker("campsite", "", "camping", Travel, 16, 5);
            Marker("fire_station", "", "firestation", Earth, 16, 7);
            Marker("bicycle_rental", "", "rental_bicycle", Travel, 16, 8);
            Marker("shop", "mall", "", Retail, 15, 4);
            Marker("", "supermarket", "supermarket", Retail, 15, 9);
            Marker("park", "park", "", Forest, 15, 4);
            Marker("zoo", "", "", Region, 14, 2);
            Marker("attraction", "", "", Region, 15, 6);
            // Suppress individual artworks before matching the gallery itself.
            labels.Add(new OmtLabelRule("art_gallery", "art", 10, Earth, 15, 7) { Visible = false });

            void Group(Color color, int zoom, int priority, OmtFontStyle font, string icon, params string[] keys)
            {
                foreach (string key in keys)
                    labels.Add(Text(key, zoom, font == OmtFontStyle.Italic ? 11 : 10.25f, color, priority)
                        .WithFont(font).WithWrap(9).WithHalo(Color.white, 0.95f).WithIcon(icon));
            }

            const string symbol = "{subclass}";
            const OmtFontStyle bold = OmtFontStyle.Bold, normal = OmtFontStyle.Regular, italic = OmtFontStyle.Italic;
            Group(Earth, 15, 7, bold, symbol, "museum", "art_gallery", "cinema", "monument", "castle", "library");
            Group(Earth, 16, 8, bold, symbol, "information", "atm", "town_hall", "police", "post", "theatre");
            Group(Earth, 18, 16, bold, symbol, "toilets", "drinking_water", "recycling", "waste_basket");
            Group(Health, 16, 5, normal, "{class}", "hospital", "pharmacy");
            Group(Health, 17, 6, normal, "{class}", "veterinary", "dentist");
            Group(Travel, 17, 6, bold, symbol, "lodging", "parking", "fuel", "car", "bicycle_parking");
            Group(Travel, 16, 5, italic, "", "harbor");
            Group(Ink, 16, 4, bold, symbol, "place_of_worship");
            Group(Forest, 16, 11, bold, symbol, "garden", "playground", "pitch", "stile", "gate");
            Group(Forest, 16, 10, italic, symbol, "stadium", "sports_centre", "water_park", "swimming_pool", "golf");
            Group(new Color32(71, 96, 65, 255), 14, 13, italic, "", "cemetery");
            Group(new Color32(85, 82, 41, 255), 16, 12, italic, "", "school", "college");
            Group(new Color32(183, 107, 17, 255), 16, 9, bold, symbol,
                "restaurant", "fast_food", "cafe", "bar", "beer", "ice_cream");
            Group(Retail, 17, 17, bold, symbol, "shop", "grocery", "bakery", "bicycle", "hairdresser",
                "butcher", "music", "clothing_store", "alcohol_shop");
            Group(new Color32(88, 91, 94, 255), 16, 20, normal, symbol, "");
            return labels;
        }

        public static List<OmtLabelRule> Housenumber() => new()
        {
            Text("", 17, 9, Muted, 10).WithWrap(0)
        };

        public static List<OmtLabelRule> MountainPeak()
        {
            var labels = new List<OmtLabelRule>();
            foreach (string key in new[] { "cliff", "ridge", "arete" })
                labels.Add(Text(key, key == "cliff" ? 14 : 13, 10, key == "cliff" ? Muted : Earth, 2)
                    .WithFont(OmtFontStyle.Italic));

            foreach (string key in new[] { "volcano", "saddle", "peak", "" })
                labels.Add(Text(key, 12, 10.25f, key == "volcano" ? Health : Earth, 1)
                    .WithIcon(key == "" ? "peak" : key).WithWrap(6).WithMaxZoom(16));
            return labels;
        }

        public static List<OmtLabelRule> AerodromeLabel()
        {
            var labels = new List<OmtLabelRule>();
            foreach (string key in new[] { "international", "public", "regional", "military", "private", "other", "" })
                labels.Add(Text(key, 11, 12, Flight, labels.Count).WithFont(OmtFontStyle.Italic)
                    .WithIcon("aerodrome.12").WithWrap(9).WithMaxZoom(17));
            return labels;
        }

        private static OmtLabelRule WaterText(string key, int zoom, float pixels) =>
            Text(key, zoom, pixels, Water, 1).WithFont(OmtFontStyle.Italic).WithWrap(6).WithHalo(Halo, 0.9f);

        public static List<OmtLabelRule> WaterName() => new()
        {
            WaterText("ocean", 0, 16), WaterText("sea", 3, 13), WaterText("strait", 8, 11),
            Text("bay", 15, 11, Water, 2).WithWrap(5), Text("lake", 15, 11, Water, 2).WithWrap(5),
            Text("", 15, 11, Water, 3).WithWrap(5)
        };

        public static List<OmtLabelRule> WaterNameLines() => new()
        {
            Text("", 3, 12, new Color32(91, 101, 182, 255), 1).WithWrap(5)
        };

        public static List<OmtLabelRule> Waterway() => new()
        {
            WaterText("river", 3, 12), WaterText("canal", 12, 12), WaterText("", 13, 11.5f)
        };

        public static List<OmtLabelRule> Park() => new()
        {
            Text("", 7, 12, Forest, 0).WithFont(OmtFontStyle.Italic).WithMaxRank(2)
                .WithHalo(new Color32(213, 248, 207, 255), 0.5f).WithWrap(10).WithMaxZoom(12)
        };

        public static List<OmtLabelRule> Aeroway() => new()
        {
            Text("gate", 16.5f, 9, Muted, 0).WithFont(OmtFontStyle.Bold),
            Text("runway", 14, 9, Ink, 1).WithFont(OmtFontStyle.Italic),
            Text("taxiway", 14, 9, Ink, 2).WithFont(OmtFontStyle.Italic)
        };

        private static readonly string[] SignedRoads = { "motorway", "trunk", "primary", "secondary", "tertiary" };

        public static List<OmtLabelRule> TransportationNames()
        {
            var labels = new List<OmtLabelRule>();
            void Street(string key, int zoom) =>
                labels.Add(Text(key, zoom, 9.25f, new Color32(20, 22, 24, 255), labels.Count + 5)
                    .WithHalo(Color.white, 1f));

            foreach (string key in SignedRoads) Street(key, key is "motorway" or "trunk" ? 11 : 12);
            foreach (string key in new[] { "minor", "service", "track", "transit", "rail" }) Street(key, 12);
            Street("path", 13);
            labels.Add(Text("ferry", 14, 10, Rail, 15).WithHalo(new Color32(179, 216, 229, 255), 1.8f));
            Street("", 12);
            return labels;
        }

        public static List<OmtLabelRule> TransportationShields()
        {
            var shields = new List<OmtLabelRule>();
            foreach (string key in SignedRoads)
            {
                // Dark text on the pale centers of the existing 42 x 16 logical-pixel shield slots.
                Color tone = key switch
                {
                    "motorway" => new Color32(99, 22, 56, 255),
                    "trunk" => new Color32(92, 40, 26, 255),
                    "primary" => new Color32(77, 52, 12, 255),
                    "secondary" => new Color32(53, 64, 23, 255),
                    _ => Ink
                };
                int zoom = key is "motorway" or "trunk" ? 9 : 12;
                shields.Add(Text(key, zoom, 11, tone, shields.Count).WithWrap(0).WithHalo(Color.clear, 0)
                    .WithIcon("road_" + key, OmtTextAnchor.Center));
            }
            return shields;
        }

        public static List<OmtLabelRule> TransportationJunctions() => new()
        {
            Text("", 14, 9, new Color32(118, 41, 68, 255), 14, "junction")
        };

        public static List<OmtLabelRule> OnewayArrows()
        {
            var arrows = new List<OmtLabelRule>();
            void Arrow(string key, string icon, float scale) =>
                arrows.Add(Text(key, 15, 1, Color.white, 20).WithHalo(Color.clear, 0)
                    .WithIcon(icon, OmtTextAnchor.Center, scale));
            foreach (string key in SignedRoads) Arrow(key, "oneway", 0.8f);
            Arrow("minor", "oneway", 0.8f);
            Arrow("service", "oneway", 0.8f);
            Arrow("path", "oneway-path", 0.7f);
            return arrows;
        }
    }
}
