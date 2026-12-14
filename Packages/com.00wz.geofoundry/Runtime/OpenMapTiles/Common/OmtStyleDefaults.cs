using System.Collections.Generic;
using UnityEngine;

namespace GeoFoundry.OpenMapTiles
{
    /// <summary>
    /// GeoFoundry surface and line defaults for OpenMapTiles 3.16.
    /// Each call gives the handler its own editable rules. Specific matches precede fallbacks.
    /// </summary>
    public static class OmtStyleDefaults
    {
        // Match the serialized terrain and building presets, including the tint used for restricted roads.
        public static Color Background => new Color(0.9482f, 0.9361f, 0.9118f);
        public static Color Building => new Color(0.8506f, 0.81592f, 0.7894f);

        private static Color Rgb(int rgb, float alpha = 1f) =>
            new Color((rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);

        private static OmtLineRule Stroke(string key, int rgb, int zoom, float meters, float pixels,
            int order = 0, string sub = "") => new OmtLineRule(key, sub, Rgb(rgb), meters, pixels, order, zoom);

        public static Color WaterIntermittent => Rgb(0xB0D9F9, 0.85f);
        public static Color WaterwayColor => Rgb(0x9CC8EC);
        public static Color WaterwayBridgeCasing => Rgb(0xB4BABA);
        public static Color WaterwayBridgeFill => Rgb(0x88CBFA);
        public const float WaterwayTunnelMinZoom = 14f;
        public const float WaterwayBridgeMeters = 2f, WaterwayBridgePixels = 0.75f;
        public const float WaterwayBridgeCasingMeters = 1.4f, WaterwayBridgeCasingPixels = 0.65f;

        public static List<OmtFillRule> WaterFills() => new()
        {
            new("ocean", "", Rgb(0xA6D2DE), 0),
            new("lake", "", Rgb(0xACD6E3), 1),
            new("", "", Rgb(0xA8D4E1), 0)
        };

        public static List<OmtLineRule> WaterwayLines() => new()
        {
            new("river", "", WaterwayColor, 7.8f, 2f, 3, 3),
            new("canal", "", WaterwayColor, 1.8f, 0.75f, 2, 12),
            new("stream", "", WaterwayColor, 1.5f, 0.65f, 1, 13),
            new("", "", WaterwayColor, 1.3f, 0.6f, 0, 13)
        };

        public static List<OmtFillRule> LandcoverFills()
        {
            var rules = new List<OmtFillRule>();

            // Use broad class colors at low zoom. Distinguish individual habitats on detailed tiles.
            void Detail(string key, int color, int order, params string[] subclasses)
            {
                foreach (string sub in subclasses)
                    rules.Add(new OmtFillRule(key, sub, Rgb(color), order, 9));
            }

            Detail("farmland", 0xF5DFBF, 12, "farm");
            Detail("farmland", 0xADDFA5, 14, "vineyard", "plant_nursery", "orchard");
            Detail("grass", 0xC2D3A7, 16, "shrubbery", "scrub", "fell");
            Detail("grass", 0xD2DCA5, 16, "heath", "tundra");
            Detail("grass", 0xD4F5D7, 22, "park", "village_green", "recreation_ground");
            Detail("grass", 0xC9E3B9, 20, "allotments", "garden", "flowerbed");
            Detail("grass", 0xCBEAAF, 18, "grass", "grassland", "meadow", "golf_course");
            Detail("wetland", 0xB3D5A9, 17, "bog", "marsh", "swamp", "wetland");
            Detail("wetland", 0xC7E4B3, 17, "wet_meadow", "reedbed", "saltmarsh");
            Detail("wetland", 0xE2DAD1, 17, "saltern", "tidalflat");
            Detail("wetland", 0xA9CC96, 17, "mangrove");
            Detail("wood", 0xADD09E, 21, "forest", "wood");
            Detail("sand", 0xFFEEB7, 24, "beach");
            Detail("sand", 0xF6ECC5, 24, "dune", "sand");
            Detail("rock", 0xEBE5DB, 23, "scree", "bare_rock");

            rules.Add(new OmtFillRule("ice", "", Rgb(0xE0EFF0), 25, 5));
            rules.Add(new OmtFillRule("farmland", "", Rgb(0xEEEFCF), 1, 7));
            rules.Add(new OmtFillRule("grass", "", Rgb(0xCDEBB3), 2, 7));
            rules.Add(new OmtFillRule("wetland", "", Rgb(0xADD3A6), 3, 7));
            rules.Add(new OmtFillRule("wood", "", Rgb(0xA9D19B), 4, 7));
            rules.Add(new OmtFillRule("rock", "", Rgb(0xEFE7DD), 5, 7));
            rules.Add(new OmtFillRule("sand", "", Rgb(0xF6EAC6), 6, 7));
            return rules;
        }

        public static List<OmtLineRule> LandcoverOutlines() => new()
        {
            Stroke("ice", 0x9ECDF7, 5, 0, 1.45f).WithDash(3.5f, 2),
            Stroke("grass", 0x60875F, 15, 0, 0.4f, sub: "recreation_ground"),
            Stroke("grass", 0xACC89C, 15, 0, 0.5f, sub: "allotments"),
            Stroke("farmland", 0xD3B68B, 15, 0, 0.5f, sub: "farm"),
            Stroke("farmland", 0xC3C6AD, 15, 0, 0.5f, sub: "farmland")
        };

        public static List<OmtFillRule> LanduseFills()
        {
            var rules = new List<OmtFillRule>();
            void District(int color, int order, int zoom, params string[] keys)
            {
                foreach (string key in keys)
                    rules.Add(new OmtFillRule(key, "", Rgb(color), order, zoom));
            }

            District(0xE3E1DF, 0, 6, "residential", "neighbourhood", "suburb", "quarter");
            District(0xEBDDE8, 1, 9, "industrial", "railway");
            District(0xDAD8CF, 2, 9, "garages", "quarry");
            District(0xFDE8E6, 2, 9, "military");
            District(0xF5DCD8, 3, 9, "commercial", "retail");
            District(0xFFFAE3, 4, 9, "university", "college", "school", "kindergarten", "library", "hospital");
            District(0xB1CEB3, 5, 9, "cemetery");
            District(0xD6FADE, 6, 9, "playground", "stadium");
            District(0xABDFCB, 7, 9, "pitch", "track");
            District(0xB2B4B4, 8, 9, "dam");
            District(0xE4E3E1, 8, 12, "bus_station");
            District(0xEDECE9, 9, 13, "parking");
            foreach (string key in new[] { "zoo", "theme_park" })
                rules.Add(new OmtFillRule(key, "", Color.clear, 0, 9) { Visible = false });
            return rules;
        }

        public static List<OmtLineRule> LanduseOutlines()
        {
            var borders = new List<OmtLineRule>();
            void Border(int color, float pixels, params string[] keys)
            {
                foreach (string key in keys) borders.Add(Stroke(key, color, 13, 0, pixels));
            }

            Border(0xBFBDBB, 0.5f, "residential", "commercial");
            Border(0xC8B2C5, 0.6f, "industrial", "railway");
            Border(0xCE9A91, 0.55f, "retail");
            Border(0xA8A987, 0.35f, "university", "college", "school", "kindergarten", "hospital");
            Border(0x739F89, 0.45f, "playground", "track", "stadium", "pitch");
            Border(0x52575B, 1.8f, "dam");
            borders.Add(new OmtLineRule("military", "", Rgb(0xF26166, 0.27f), 0, 2, 1, 13));
            foreach (string key in new[] { "zoo", "theme_park" })
                borders.Add(new OmtLineRule(key, "", Rgb(0x79314F, 0.26f), 0, 5, 2, 13)
                    .WithOverlay(Rgb(0x761D48), 0.2f));
            return borders;
        }

        public static List<OmtFillRule> ParkFills() => new() { new("", "", Rgb(0x96C486, 0.15f), 0, 8) };
        public static List<OmtLineRule> ParkOutlines() => new()
        {
            new OmtLineRule("", "", Rgb(0x98C681, 0.78f), 0, 3.5f, 0, 8).WithOverlay(Rgb(0x609F51), 0.4f)
        };

        public static List<OmtFillRule> AerowayFills() => new() { new("", "", Rgb(0xE7E6DF), 0, 11) };
        public static List<OmtLineRule> AerowayLines() => new()
        {
            Stroke("runway", 0xB1B6CF, 11, 19, 7, 1),
            Stroke("taxiway", 0xB9BED3, 11, 9, 3)
        };

        public static Color BoundaryDisputed => Rgb(0x837E9D);
        public static List<OmtLineRule> BoundaryLines()
        {
            var borders = new List<OmtLineRule>
            {
                Stroke("2", 0xA27DA2, 0, 0, 2.9f, 3),
                Stroke("3", 0x845789, 5, 0, 1.7f, 2).WithDash(5, 2.5f),
                Stroke("4", 0x885B86, 3, 0, 1.5f, 1).WithDash(4, 2.5f)
            };
            // Local borders are opt-in. Keep every level available in the inspector.
            for (int level = 5; level <= 10; level++)
            {
                int zoom = level <= 6 ? 10 : level <= 8 ? 12 : 13;
                var local = Stroke(level.ToString(), 0xA787A4, zoom, 0, 1.25f - 0.065f * level).WithDash(3, 2);
                local.Visible = false;
                borders.Add(local);
            }
            return borders;
        }

        public static List<OmtLineRule> BoundaryAreaOutlines() => new()
        {
            Stroke("aboriginal_lands", 0xBC8B58, 4, 0, 1.25f).WithDash(3, 2.5f)
        };

        public static Color BridgeCasing => Rgb(0x191B20);

        public static List<OmtLineRule> TransportationLines()
        {
            var lines = new List<OmtLineRule>();
            // Projected road widths have a screen-space floor. The real-width material ignores that floor.
            void Road(string key, int zoom, int order, float width, float pixels, int fill, int edge)
            {
                var road = Stroke(key, fill, zoom, width, pixels, order)
                    .WithCasing(Rgb(edge), 0.65f, key == "minor" ? 0f : 0.55f);
                if (key == "minor") road.WithCasingMinZoom(13);
                if (key == "trunk" || key == "service") road.WithBridgeCasing(Rgb(edge));
                lines.Add(road);
            }

            Road("motorway", 5, 90, 15, 8.5f, 0xEA92A6, 0xD93F75);
            Road("trunk", 5, 80, 12.5f, 5, 0xF9AE9C, 0xC54F36);
            Road("primary", 8, 70, 12.5f, 5, 0xFBD6A4, 0xA77B15);
            Road("secondary", 9, 60, 13, 5.5f, 0xF4FABE, 0x77832B);
            Road("tertiary", 11, 50, 15, 4, 0xFFFFFE, 0x939698);
            Road("minor", 12, 40, 8.5f, 0, 0xFFFFFF, 0xB6B9BB);
            Road("service", 13, 30, 3.5f, 1.2f, 0xFFFEFC, 0xBDBAB5);
            lines.Add(Stroke("busway", 0xCFDFF3, 12, 3.5f, 1.2f, 31).WithCasing(Rgb(0x91A7C9), 0.6f, 0.5f));
            lines.Add(Stroke("bus_guideway", 0x829EC0, 13, 3, 0.7f, 31));
            lines.Add(Stroke("raceway", 0xFCBDC9, 12, 10, 3, 32));
            lines.Add(Stroke("track", 0xAB863B, 12, 0, 1.6f, 25).WithRealWidth(3).WithDash(3, 2)
                .WithCasing(Rgb(0xFFFFFF, 0.55f), 0.4f, 0.45f).WithCasingMinZoom(13));

            // Some path types have their own surface. Test these before the general footpath.
            lines.Add(Stroke("path", 0xDFE0EC, 12, 8, 1.5f, 11, "pedestrian").WithCasing(Rgb(0x9DA1AA)));
            lines.Add(Stroke("path", 0xBCBEC1, 13, 3, 0.85f, 10, "platform"));
            void Trail(string sub, int tint, float pixels, float dash, float gap)
            {
                lines.Add(Stroke("path", tint, sub == "corridor" ? 14 : 12, 0, pixels, 15, sub)
                    .WithRealWidth(2).WithDash(dash, gap)
                    .WithCasing(Rgb(0xF3F4F7, 0.62f), 1, 0).WithCasingMinZoom(15));
            }
            Trail("cycleway", 0x2F43DB, 0.9f, 2, 2);
            Trail("bridleway", 0x238445, 0.9f, 2, 2);
            Trail("steps", 0xF37E77, 1.7f, 0.5f, 0.6f);
            Trail("corridor", 0xEBA09C, 1, 2, 1);
            Trail("", 0xF2786E, 1, 2, 1.2f);

            lines.Add(Stroke("rail", 0x818389, 8, 2.5f, 2.25f, 95).WithOverlay(Color.white, 0.58f, 1.6f, 1.6f));
            lines.Add(Stroke("transit", 0x808689, 14, 1.5f, 1.2f, 94, "subway").WithDash(1.2f, 1.2f));
            foreach (string sub in new[] { "tram", "monorail", "" })
                lines.Add(Stroke("transit", 0x808389, sub == "" ? 12 : 14, 1, 1, 96, sub)
                    .WithOverlay(Rgb(0xBCBDBF), 1.5f, 0.4f, 6));
            lines.Add(Stroke("aerialway", 0x777B81, 13, 1.5f, 1.4f, 97).WithOverlay(Rgb(0x44484D), 1.2f, 0.6f, 10));
            lines.Add(Stroke("ferry", 0x8586EB, 6, 0, 1, 98).WithRealWidth(5).WithDash(2.5f, 2));
            lines.Add(Stroke("pier", 0xF5F0E3, 13, 1.6f, 1, 5));

            // Derive construction colors from the corresponding finished road on every fresh preset.
            foreach (string key in new[] { "motorway", "trunk", "primary", "secondary", "tertiary",
                         "minor", "service", "raceway", "track", "path" })
            {
                var road = lines.Find(r => r.Class == key && r.Subclass == "");
                int zoom = key switch
                {
                    "path" or "track" => 14,
                    "minor" => 13,
                    "trunk" => 7,
                    _ => road.MinZoom
                };
                var color = key is "minor" or "tertiary" ? Rgb(0xC3C6C9) : road.Color;
                lines.Add(new OmtLineRule(key + "_construction", "", color,
                    Mathf.Min(7.5f, road.WidthMeters), Mathf.Clamp(road.MinWidthPixels, 1, 3), 33, zoom)
                    .WithRealWidth(road.RealWidthMeters).WithOverlay(Color.white, 1, 1.25f, 1));
            }
            return lines;
        }

        public static List<OmtFillRule> TransportationAreas() => new()
        {
            new("pier", "", Rgb(0xF5F0E3), 0, 13),
            new("bridge", "", Rgb(0xBBBCBC), 1, 13),
            new("path", "platform", Rgb(0xBCBEC1), 2, 13),
            new("", "", Rgb(0xDFE0EC), 3, 13)
        };

        public static List<OmtLineRule> MountainLines() => new()
        {
            Stroke("cliff", 0x747578, 13, 0, 1.45f, 1),
            Stroke("ridge", 0xB79470, 13, 0, 1).WithDash(3, 2.5f),
            Stroke("arete", 0xA68563, 13, 0, 1).WithDash(3, 2.5f)
        };
    }
}
