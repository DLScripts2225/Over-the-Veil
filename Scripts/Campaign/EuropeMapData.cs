namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public enum EuropeTerrainKind { Sea, Plains, Forest, Hills, Mountain, River }

public enum CityRole { Capital, Industrial, Fortress, Port, Farm }

public enum SettlementTier { Capital, MajorCity, Town }

public sealed record ProvinceDef(string Id, string Name, CampaignFaction DefaultFaction, string CapitalCityId);

public sealed record CityDef(
    string Id,
    string Name,
    string ProvinceId,
    CampaignFaction DefaultFaction,
    CityRole Role,
    float X,
    float Z,
    bool IsCapital = false,
    bool IsFortified = false,
    bool IsPort = false,
    SettlementTier Tier = SettlementTier.MajorCity);

public sealed record SeaLaneDef(string CityA, string CityB);

/// <summary>
/// Polygon-backed 1914 European geography using a precomputed 2D Signed Distance Field (SDF),
/// 9 provinces, 38 historical cities & strategic towns, major river corridors, and sculpted mountain ranges.
/// </summary>
public static class EuropeMapData
{
    public const float MapWidth = 96f;
    public const float MapDepth = 64f;
    public const float HalfW = MapWidth * 0.5f;   // 48
    public const float HalfD = MapDepth * 0.5f;   // 32

    private const int SdfW = 384;
    private const int SdfH = 256;
    private static readonly float[] _coastSdf;

    public static readonly IReadOnlyList<ProvinceDef> Provinces = new ProvinceDef[]
    {
        new("uk_south",     "Southern England",       CampaignFaction.UnitedKingdom, "london"),
        new("uk_north",     "Northern Britain & Eire",CampaignFaction.UnitedKingdom, "birmingham"),
        new("fr_north",     "Northern France",        CampaignFaction.France,        "paris"),
        new("fr_south",     "Southern France",        CampaignFaction.France,        "lyon"),
        new("belgium",      "Belgium",                CampaignFaction.Belgium,       "brussels"),
        new("de_west",      "Rhineland & Bavaria",    CampaignFaction.Germany,       "essen"),
        new("de_prussia",   "Prussia",                CampaignFaction.Germany,       "berlin"),
        new("ah_west",      "Austria & Bohemia",      CampaignFaction.AustriaHungary,"vienna"),
        new("ah_east",      "Hungary & Galicia",      CampaignFaction.AustriaHungary,"budapest"),
    };

    public static readonly IReadOnlyList<CityDef> Cities = new CityDef[]
    {
        // United Kingdom
        new("london",     "London",             "uk_south", CampaignFaction.UnitedKingdom, CityRole.Capital,    -19.0f,  -9.2f, IsCapital: true, IsPort: true, Tier: SettlementTier.Capital),
        new("dover",      "Dover",              "uk_south", CampaignFaction.UnitedKingdom, CityRole.Port,       -17.0f,  -9.6f, IsFortified: true, IsPort: true, Tier: SettlementTier.Town),
        new("cardiff",    "Cardiff",            "uk_south", CampaignFaction.UnitedKingdom, CityRole.Industrial, -27.2f, -10.2f, IsPort: true, Tier: SettlementTier.MajorCity),
        new("birmingham", "Birmingham",         "uk_north", CampaignFaction.UnitedKingdom, CityRole.Industrial, -23.0f, -12.5f, IsCapital: true, Tier: SettlementTier.Capital),
        new("manchester", "Manchester",         "uk_north", CampaignFaction.UnitedKingdom, CityRole.Port,       -24.0f, -16.2f, IsPort: true, Tier: SettlementTier.MajorCity),
        new("edinburgh",  "Edinburgh",          "uk_north", CampaignFaction.UnitedKingdom, CityRole.Port,       -23.2f, -23.4f, IsPort: true, Tier: SettlementTier.MajorCity),
        new("glasgow",    "Glasgow",            "uk_north", CampaignFaction.UnitedKingdom, CityRole.Port,       -26.2f, -23.8f, IsPort: true, Tier: SettlementTier.MajorCity),
        new("dublin",     "Dublin",             "uk_north", CampaignFaction.UnitedKingdom, CityRole.Farm,       -33.2f, -15.2f, IsPort: true, Tier: SettlementTier.MajorCity),

        // France
        new("paris",      "Paris",              "fr_north", CampaignFaction.France,        CityRole.Capital,    -14.2f,   1.2f, IsCapital: true, Tier: SettlementTier.Capital),
        new("lille",      "Lille",              "fr_north", CampaignFaction.France,        CityRole.Industrial, -11.5f,  -4.8f, Tier: SettlementTier.MajorCity),
        new("amiens",     "Amiens",             "fr_north", CampaignFaction.France,        CityRole.Industrial, -13.4f,  -2.4f, Tier: SettlementTier.MajorCity),
        new("reims",      "Reims",              "fr_north", CampaignFaction.France,        CityRole.Fortress,    -9.8f,  -0.6f, IsFortified: true, Tier: SettlementTier.Town),
        new("verdun",     "Verdun",             "fr_north", CampaignFaction.France,        CityRole.Fortress,    -6.2f,   0.4f, IsFortified: true, Tier: SettlementTier.MajorCity),
        new("lyon",       "Lyon",               "fr_south", CampaignFaction.France,        CityRole.Industrial,  -9.8f,  11.5f, IsCapital: true, Tier: SettlementTier.Capital),
        new("marseille",  "Marseille",          "fr_south", CampaignFaction.France,        CityRole.Port,        -9.8f,  19.0f, IsPort: true, Tier: SettlementTier.MajorCity),
        new("bordeaux",   "Bordeaux",           "fr_south", CampaignFaction.France,        CityRole.Farm,       -22.8f,  13.2f, IsPort: true, Tier: SettlementTier.MajorCity),

        // Belgium
        new("brussels",   "Brussels",           "belgium",  CampaignFaction.Belgium,       CityRole.Capital,     -8.0f,  -6.8f, IsCapital: true, Tier: SettlementTier.Capital),
        new("antwerp",    "Antwerp",            "belgium",  CampaignFaction.Belgium,       CityRole.Port,        -8.6f,  -9.0f, IsFortified: true, IsPort: true, Tier: SettlementTier.MajorCity),
        new("liege",      "Liège",              "belgium",  CampaignFaction.Belgium,       CityRole.Fortress,    -5.0f,  -6.2f, IsFortified: true, Tier: SettlementTier.MajorCity),
        new("namur",      "Namur",              "belgium",  CampaignFaction.Belgium,       CityRole.Fortress,    -6.8f,  -4.2f, IsFortified: true, Tier: SettlementTier.Town),
        new("ypres",      "Ypres",              "belgium",  CampaignFaction.Belgium,       CityRole.Fortress,   -11.0f,  -6.8f, IsFortified: true, Tier: SettlementTier.MajorCity),

        // German Empire
        new("berlin",     "Berlin",             "de_prussia",CampaignFaction.Germany,      CityRole.Capital,      9.2f, -10.2f, IsCapital: true, Tier: SettlementTier.Capital),
        new("hamburg",    "Hamburg",            "de_prussia",CampaignFaction.Germany,      CityRole.Port,         1.2f, -14.0f, IsPort: true, Tier: SettlementTier.MajorCity),
        new("dresden",    "Dresden",            "de_prussia",CampaignFaction.Germany,      CityRole.Industrial,  11.8f,  -4.8f, Tier: SettlementTier.MajorCity),
        new("breslau",    "Breslau",            "de_prussia",CampaignFaction.Germany,      CityRole.Industrial,  16.2f,  -4.0f, Tier: SettlementTier.MajorCity),
        new("konigsberg", "Königsberg",         "de_prussia",CampaignFaction.Germany,      CityRole.Fortress,    23.0f, -16.0f, IsFortified: true, IsPort: true, Tier: SettlementTier.MajorCity),
        new("essen",      "Essen (Ruhr)",       "de_west",  CampaignFaction.Germany,       CityRole.Industrial,  -2.8f,  -7.2f, IsCapital: true, Tier: SettlementTier.Capital),
        new("cologne",    "Cologne",            "de_west",  CampaignFaction.Germany,       CityRole.Fortress,    -2.4f,  -3.4f, IsFortified: true, Tier: SettlementTier.MajorCity),
        new("metz",       "Metz / Strasbourg",  "de_west",  CampaignFaction.Germany,       CityRole.Fortress,    -2.2f,   1.2f, IsFortified: true, Tier: SettlementTier.MajorCity),
        new("munich",     "Munich",             "de_west",  CampaignFaction.Germany,       CityRole.Industrial,   5.2f,   6.0f, Tier: SettlementTier.MajorCity),

        // Austria-Hungary
        new("vienna",     "Vienna",             "ah_west",  CampaignFaction.AustriaHungary,CityRole.Capital,     16.0f,   6.2f, IsCapital: true, Tier: SettlementTier.Capital),
        new("prague",     "Prague",             "ah_west",  CampaignFaction.AustriaHungary,CityRole.Industrial,  11.8f,   0.0f, Tier: SettlementTier.MajorCity),
        new("graz",       "Graz",               "ah_west",  CampaignFaction.AustriaHungary,CityRole.Farm,        15.2f,  11.4f, Tier: SettlementTier.Town),
        new("trieste",    "Trieste",            "ah_west",  CampaignFaction.AustriaHungary,CityRole.Port,        11.8f,  14.2f, IsPort: true, Tier: SettlementTier.MajorCity),
        new("budapest",   "Budapest",           "ah_east",  CampaignFaction.AustriaHungary,CityRole.Farm,        22.2f,   9.0f, IsCapital: true, Tier: SettlementTier.Capital),
        new("krakow",     "Kraków",             "ah_east",  CampaignFaction.AustriaHungary,CityRole.Fortress,    21.5f,   0.6f, IsFortified: true, Tier: SettlementTier.MajorCity),
        new("lemberg",    "Lemberg (Lviv)",     "ah_east",  CampaignFaction.AustriaHungary,CityRole.Fortress,    29.0f,   2.2f, IsFortified: true, Tier: SettlementTier.MajorCity),
        new("sarajevo",   "Sarajevo",           "ah_east",  CampaignFaction.AustriaHungary,CityRole.Fortress,    22.0f,  20.0f, IsFortified: true, Tier: SettlementTier.MajorCity),
    };

    public static readonly IReadOnlyList<(string A, string B)> RoadLinks = new[]
    {
        ("glasgow", "edinburgh"), ("glasgow", "manchester"), ("edinburgh", "manchester"),
        ("manchester", "birmingham"), ("birmingham", "cardiff"), ("birmingham", "london"),
        ("london", "dover"), ("dover", "lille"), ("dover", "ypres"),
        ("london", "lille"), ("london", "ypres"), ("london", "antwerp"), ("manchester", "dublin"),
        ("ypres", "lille"), ("ypres", "brussels"), ("antwerp", "brussels"), ("brussels", "liege"),
        ("brussels", "namur"), ("liege", "namur"), ("namur", "verdun"), ("namur", "reims"),
        ("lille", "amiens"), ("amiens", "paris"), ("amiens", "reims"),
        ("paris", "reims"), ("reims", "verdun"), ("paris", "bordeaux"), ("paris", "lyon"),
        ("lyon", "marseille"), ("bordeaux", "marseille"), ("verdun", "metz"), ("verdun", "liege"),
        ("liege", "essen"), ("liege", "cologne"), ("essen", "cologne"), ("cologne", "metz"),
        ("essen", "hamburg"), ("metz", "munich"),
        ("hamburg", "berlin"), ("berlin", "dresden"), ("dresden", "breslau"), ("dresden", "prague"),
        ("berlin", "breslau"), ("berlin", "konigsberg"), ("berlin", "prague"),
        ("munich", "vienna"), ("munich", "prague"), ("prague", "vienna"), ("prague", "breslau"),
        ("breslau", "krakow"), ("krakow", "vienna"), ("krakow", "lemberg"),
        ("vienna", "graz"), ("graz", "trieste"), ("graz", "budapest"),
        ("vienna", "trieste"), ("vienna", "budapest"), ("budapest", "lemberg"), ("budapest", "sarajevo"),
        ("breslau", "lemberg"), ("trieste", "sarajevo"),
    };

    public static readonly IReadOnlyList<SeaLaneDef> SeaLanes = new[]
    {
        new SeaLaneDef("london", "ypres"),
        new SeaLaneDef("london", "antwerp"),
        new SeaLaneDef("london", "lille"),
        new SeaLaneDef("dover", "ypres"),
        new SeaLaneDef("manchester", "dublin"),
    };

    // Major European river corridors (Rhine, Seine, Somme, Meuse, Elbe, Danube, Vistula, Po) + Thames, Rhône, Loire, Oder
    private static readonly (float AX, float AZ, float BX, float BZ, bool Major)[] Rivers =
    {
        // Thames
        (-24.8f, -10.0f, -21.2f, -9.8f, false), (-21.2f, -9.8f, -19.0f, -9.2f, false), (-19.0f, -9.2f, -17.0f, -9.3f, false),
        // Seine
        (-8.6f, 5.2f, -11.5f, 2.8f, false), (-11.5f, 2.8f, -14.2f, 1.2f, true),
        (-14.2f, 1.2f, -17.2f, -0.8f, true), (-17.2f, -0.8f, -19.6f, -2.5f, true),
        // Somme
        (-11.2f, -2.8f, -13.6f, -4.0f, false), (-13.6f, -4.0f, -15.6f, -5.0f, false),
        // Loire
        (-12.5f, 10.2f, -16.8f, 6.8f, false), (-16.8f, 6.8f, -21.8f, 6.4f, false), (-21.8f, 6.4f, -25.0f, 6.0f, false),
        // Rhône
        (-6.2f, 11.2f, -9.8f, 11.5f, false), (-9.8f, 11.5f, -9.6f, 15.8f, true), (-9.6f, 15.8f, -10.2f, 19.6f, true),
        // Meuse
        (-5.6f, 5.2f, -6.2f, 0.4f, true), (-6.2f, 0.4f, -6.4f, -3.5f, true),
        (-6.4f, -3.5f, -5.0f, -6.2f, true), (-5.0f, -6.2f, -5.8f, -9.6f, true), (-5.8f, -9.6f, -7.2f, -11.0f, true),
        // Rhine (Swiss Alps -> Basel -> Strasbourg -> Mainz -> Essen/Ruhr -> Dutch delta)
        (-1.2f, 9.2f, -2.0f, 6.0f, true), (-2.0f, 6.0f, -1.8f, 2.2f, true),
        (-1.8f, 2.2f, -2.0f, -2.4f, true), (-2.0f, -2.4f, -2.8f, -7.2f, true), (-2.8f, -7.2f, -5.8f, -10.8f, true),
        // Elbe (Bohemia -> Dresden -> Magdeburg -> Hamburg -> North Sea)
        (11.8f, 0.0f, 9.2f, -3.5f, false), (9.2f, -3.5f, 5.6f, -8.8f, true),
        (5.6f, -8.8f, 1.2f, -14.0f, true), (1.2f, -14.0f, -0.4f, -15.4f, true),
        // Danube (Black Forest -> Regensburg -> Passau -> Vienna -> Budapest -> Belgrade -> Lower Danube)
        (0.5f, 6.4f, 4.8f, 5.0f, true), (4.8f, 5.0f, 10.6f, 5.2f, true), (10.6f, 5.2f, 16.0f, 6.2f, true),
        (16.0f, 6.2f, 22.2f, 9.0f, true), (22.2f, 9.0f, 25.0f, 16.2f, true), (25.0f, 16.2f, 32.5f, 19.5f, true),
        // Oder
        (16.2f, -4.0f, 14.5f, -9.2f, false), (14.5f, -9.2f, 13.0f, -14.6f, false),
        // Vistula (Carpathians -> Warsaw -> Toruń -> Gulf of Danzig)
        (22.2f, 1.0f, 22.8f, -5.5f, true), (22.8f, -5.5f, 20.5f, -10.8f, true), (20.5f, -10.8f, 18.6f, -14.6f, true),
        // Po (Piedmont -> Turin/Milan -> Po Delta / Adriatic)
        (-0.8f, 15.6f, 3.2f, 15.4f, true), (3.2f, 15.4f, 7.6f, 15.6f, true), (7.6f, 15.6f, 10.6f, 15.9f, true),
    };

    // Detailed 1914 European landmass polygons (world X in [-48, 48], Z in [-32, 32])
    private static readonly (float X, float Z)[][] LandPolygons =
    {
        // Continental Europe (Iberia -> France -> Benelux -> Jutland -> Baltic -> Russia -> Balkans -> Italy -> Riviera)
        new[]
        {
            (-34.0f, 32.0f), (-35.5f, 25.5f), (-32.0f, 21.5f), (-26.5f, 20.2f), (-24.6f, 17.5f),
            (-24.2f, 13.8f), (-23.8f,  9.5f), (-24.6f,  6.2f), (-27.8f,  4.2f), (-28.6f,  1.6f),
            (-26.8f, -0.4f), (-23.8f, -0.8f), (-22.8f, -2.8f), (-21.0f, -2.8f), (-19.2f, -2.2f),
            (-16.8f, -3.5f), (-14.8f, -5.6f), (-12.8f, -7.2f), (-11.0f, -8.4f), (-8.8f, -10.2f),
            (-7.0f, -12.0f), (-4.5f, -13.2f), (-1.4f, -13.6f), ( 0.0f, -15.2f), (-0.8f, -18.5f),
            (-0.9f, -22.8f), ( 0.6f, -24.6f), ( 2.5f, -23.8f), ( 2.8f, -19.2f), ( 3.0f, -16.6f),
            ( 5.0f, -15.0f), ( 8.8f, -15.6f), (12.8f, -15.4f), (16.4f, -14.8f), (19.0f, -15.2f),
            (21.4f, -17.4f), (23.6f, -17.8f), (25.6f, -19.2f), (27.6f, -22.2f), (30.2f, -25.8f),
            (33.8f, -28.8f), (37.0f, -32.0f), (48.0f, -32.0f), (48.0f,  32.0f), (29.5f,  32.0f),
            (26.0f,  28.2f), (22.5f,  24.2f), (19.2f,  20.6f), (15.8f,  17.4f), (12.8f,  14.8f),
            (11.0f,  14.8f), ( 9.8f,  16.4f), (10.6f,  18.8f), (13.2f,  21.8f), (16.2f,  25.2f),
            (18.0f,  27.8f), (16.4f,  29.2f), (14.4f,  29.8f), (12.2f,  28.2f), (10.2f,  24.8f),
            ( 7.2f,  21.6f), ( 4.0f,  18.6f), ( 1.4f,  17.0f), (-1.8f,  16.8f), (-5.2f,  18.4f),
            (-8.8f,  20.0f), (-12.8f, 20.6f), (-15.0f, 22.8f), (-15.8f, 26.8f), (-17.2f, 32.0f),
        },
        // Great Britain (Cornwall, Wales, England, Scotland)
        new[]
        {
            (-30.5f, -7.8f), (-27.0f, -7.6f), (-23.2f, -7.8f), (-19.8f, -8.2f), (-17.2f, -8.6f),
            (-16.2f, -10.8f), (-16.8f, -12.6f), (-18.6f, -13.6f), (-19.2f, -16.2f), (-20.4f, -19.2f),
            (-21.8f, -22.2f), (-21.8f, -25.2f), (-22.8f, -27.8f), (-25.8f, -29.2f), (-28.6f, -27.6f),
            (-29.2f, -24.2f), (-27.8f, -20.8f), (-26.2f, -18.0f), (-26.0f, -15.6f), (-27.6f, -14.2f),
            (-29.4f, -12.4f), (-29.2f,  -9.8f),
        },
        // Ireland
        new[]
        {
            (-38.2f, -16.8f), (-37.2f, -12.2f), (-34.2f, -10.4f), (-32.0f, -11.8f),
            (-31.8f, -15.4f), (-32.4f, -18.6f), (-34.8f, -20.0f), (-37.4f, -19.0f),
        },
        // Corsica
        new[]
        {
            (-4.2f, 21.6f), (-2.6f, 20.6f), (-1.8f, 22.8f), (-2.4f, 24.8f), (-4.0f, 24.2f),
        },
        // Sardinia
        new[]
        {
            (-4.8f, 26.2f), (-2.6f, 25.8f), (-2.0f, 28.4f), (-3.6f, 29.8f), (-5.2f, 28.6f),
        },
        // Sicily
        new[]
        {
            (8.2f, 30.2f), (12.2f, 29.6f), (12.6f, 31.8f), (9.4f, 32.2f), (7.6f, 31.2f),
        },
        // Zealand (Denmark)
        new[]
        {
            (3.6f, -18.2f), (5.8f, -18.2f), (6.0f, -20.4f), (3.8f, -20.2f),
        },
        // Southern Scandinavia (Norway / Sweden framing North Sea, Skagerrak, Kattegat & Baltic)
        new[]
        {
            (-3.0f, -32.0f), (-2.2f, -27.2f), (1.8f, -26.8f), (4.6f, -28.4f), (6.6f, -24.8f),
            (8.4f, -22.2f), (12.2f, -22.4f), (14.6f, -25.4f), (17.2f, -28.6f), (21.5f, -32.0f),
        },
    };

    static EuropeMapData()
    {
        _coastSdf = new float[SdfW * SdfH];
        for (int gz = 0; gz < SdfH; gz++)
        {
            float v = (float)gz / (SdfH - 1);
            float wz = (v - 0.5f) * MapDepth;
            for (int gx = 0; gx < SdfW; gx++)
            {
                float u = (float)gx / (SdfW - 1);
                float wx = (u - 0.5f) * MapWidth;
                _coastSdf[gz * SdfW + gx] = ComputeRawSignedDist(wx, wz);
            }
        }
    }

    private static float ComputeRawSignedDist(float x, float z)
    {
        bool inside = false;
        float minDistSq = float.MaxValue;

        foreach (var poly in LandPolygons)
        {
            int n = poly.Length;
            bool polyInside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = poly[j];
                var b = poly[i];
                float dSq = SegDistSq(x, z, a.X, a.Z, b.X, b.Z);
                if (dSq < minDistSq) minDistSq = dSq;

                bool intersect = ((a.Z > z) != (b.Z > z))
                    && (x < (b.X - a.X) * (z - a.Z) / (b.Z - a.Z + 1e-6f) + a.X);
                if (intersect) polyInside = !polyInside;
            }
            if (polyInside) inside = true;
        }

        float dist = MathF.Sqrt(minDistSq);
        float sd = inside ? dist : -dist;

        // Subtle multi-octave organic coastal modulation (keeps cities safely intact)
        float n1 = MathF.Sin(x * 0.72f + z * 0.51f) * MathF.Cos(z * 0.84f - x * 0.37f);
        float n2 = (ValueNoise(x * 0.95f + 13.7f, z * 0.95f - 7.3f) - 0.5f) * 2f;
        return sd + n1 * 0.16f + n2 * 0.14f;
    }

    public static float SampleCoastSignedDist(float x, float z)
    {
        float u = Math.Clamp(x / MapWidth + 0.5f, 0f, 1f) * (SdfW - 1);
        float v = Math.Clamp(z / MapDepth + 0.5f, 0f, 1f) * (SdfH - 1);
        int x0 = (int)u;
        int z0 = (int)v;
        int x1 = Math.Min(x0 + 1, SdfW - 1);
        int z1 = Math.Min(z0 + 1, SdfH - 1);
        float tx = u - x0;
        float tz = v - z0;

        float d00 = _coastSdf[z0 * SdfW + x0];
        float d10 = _coastSdf[z0 * SdfW + x1];
        float d01 = _coastSdf[z1 * SdfW + x0];
        float d11 = _coastSdf[z1 * SdfW + x1];
        return (d00 * (1f - tx) + d10 * tx) * (1f - tz) + (d01 * (1f - tx) + d11 * tx) * tz;
    }

    public static bool IsLand(float x, float z) => SampleCoastSignedDist(x, z) > 0f;

    public static float SampleCoastFactor(float x, float z)
    {
        float sd = SampleCoastSignedDist(x, z);
        if (sd <= 0f) return 0f;
        return Math.Clamp(sd / 2.2f, 0f, 1f);
    }

    public static float SampleHeight(float x, float z)
    {
        float sd = SampleCoastSignedDist(x, z);
        if (sd <= 0f) return 0f;

        float coast = Math.Clamp(sd / 2.2f, 0f, 1f);
        float ridge = RidgedFbm(x * 0.46f, z * 0.46f, 3);
        float relief = 0f;

        // Alps (arc south of Munich, north of Po Valley)
        float alpsEnv = Gaussian(x, z, -4.5f, 15.2f, 2.2f, 2.0f) * 0.65f
                      + Gaussian(x, z,  0.5f, 11.4f, 3.8f, 1.9f) * 1.05f
                      + Gaussian(x, z,  5.5f, 10.6f, 3.8f, 1.9f) * 1.10f
                      + Gaussian(x, z, 10.2f, 10.0f, 3.0f, 1.8f) * 0.85f;
        relief += MathF.Min(1.65f, alpsEnv * (0.62f + 0.72f * ridge));

        // Pyrenees
        relief += 1.28f * Gaussian(x, z, -20.0f, 21.2f, 5.8f, 1.6f) * (0.65f + 0.55f * ridge);

        // Carpathians (crescent arc)
        float carpEnv = Gaussian(x, z, 21.5f,  2.8f, 3.8f, 2.0f) * 0.78f
                      + Gaussian(x, z, 27.5f,  5.2f, 3.6f, 2.8f) * 1.05f
                      + Gaussian(x, z, 30.5f, 11.2f, 2.6f, 3.6f) * 0.92f;
        relief += MathF.Min(1.40f, carpEnv * (0.65f + 0.55f * ridge));

        // Vosges & Ardennes
        relief += 0.94f * Gaussian(x, z, -3.2f, 3.8f, 1.6f, 2.8f) * (0.72f + 0.38f * ridge);
        relief += 0.72f * Gaussian(x, z, -5.2f, -3.4f, 2.6f, 2.0f) * (0.78f + 0.28f * ridge);

        // Apennines (Italian spine)
        relief += 0.88f * Gaussian(x, z, 2.5f, 18.0f, 2.4f, 1.8f) * (0.70f + 0.40f * ridge);
        relief += 0.92f * Gaussian(x, z, 6.5f, 21.5f, 2.2f, 2.4f) * (0.70f + 0.40f * ridge);
        relief += 0.85f * Gaussian(x, z, 10.5f, 25.5f, 2.0f, 2.4f) * (0.70f + 0.40f * ridge);

        // Massif Central, Black Forest/Eifel & Bavarian highlands
        relief += 0.82f * Gaussian(x, z, -14.0f, 12.8f, 3.6f, 2.8f) * (0.75f + 0.35f * ridge);
        relief += 0.60f * Gaussian(x, z,  2.0f, -2.5f, 3.4f, 2.6f);
        relief += 0.62f * Gaussian(x, z,  5.0f,  5.6f, 3.6f, 2.0f);

        // Scottish Highlands, Welsh hills & Pennines
        relief += 1.12f * Gaussian(x, z, -26.0f, -24.8f, 2.4f, 2.6f) * (0.65f + 0.55f * ridge);
        relief += 0.68f * Gaussian(x, z, -26.4f, -10.5f, 1.6f, 1.8f);
        relief += 0.56f * Gaussian(x, z, -23.8f, -15.5f, 1.6f, 3.0f);

        // Dinaric Alps & Bohemian uplands
        relief += 1.12f * Gaussian(x, z, 20.5f, 18.5f, 4.4f, 3.2f) * (0.65f + 0.55f * ridge);
        relief += 0.64f * Gaussian(x, z, 11.8f,  0.0f, 3.8f, 2.6f);

        // Flanders / Picardy gentle ridges
        relief += 0.16f * Gaussian(x, z, -11.0f, -3.5f, 3.0f, 2.0f);

        // Gentle terrain undulation
        relief += 0.11f * (MathF.Sin(x * 0.28f) * MathF.Cos(z * 0.32f) + 0.5f * MathF.Sin(x * 0.55f - z * 0.45f));

        // Taper elevation cleanly near coastlines
        float h = 0.13f + MathF.Max(0f, relief) * coast;

        // Flatten Danube / Hungarian basin & Po Valley
        float danubeBasin = Gaussian(x, z, 22.5f, 10.5f, 4.5f, 3.2f);
        h = h * (1f - danubeBasin * 0.55f) + 0.20f * (danubeBasin * 0.55f);
        float poBasin = Gaussian(x, z, 4.8f, 15.6f, 4.5f, 1.6f);
        h = h * (1f - poBasin * 0.58f) + 0.18f * (poBasin * 0.58f);

        // Carve recessed river valleys & inner channels on lowlands/gentle hills (above ocean plane)
        float rDist = SampleRiverDist(x, z);
        if (rDist < 1.15f && h < 0.85f)
        {
            float riverMask = Math.Clamp((0.85f - h) / 0.30f, 0f, 1f);
            float valley = (1f - rDist / 1.15f) * 0.20f * riverMask;
            float channel = rDist < 0.40f ? (1f - rDist / 0.40f) * 0.12f * riverMask : 0f;
            h = MathF.Max(0.098f, h - valley - channel);
        }

        return MathF.Max(0.08f, h);
    }

    public static IReadOnlyList<(float AX, float AZ, float BX, float BZ, bool Major)> RiverSegments => Rivers;

    /// <summary>Returns smooth 0..1 mask inside carved river water channels on land.</summary>
    public static float SampleRiverChannelMask(float x, float z)
    {
        float sd = SampleCoastSignedDist(x, z);
        if (sd < 0.08f) return 0f;

        float best = 99f;
        bool bestMajor = false;
        foreach (var r in Rivers)
        {
            float d = SegDist(x, z, r.AX, r.AZ, r.BX, r.BZ);
            float normalized = d / (r.Major ? 0.30f : 0.21f);
            if (normalized < best)
            {
                best = normalized;
                bestMajor = r.Major;
            }
        }
        if (best >= 1.0f) return 0f;

        float h = SampleHeight(x, z);
        float hFade = Math.Clamp((0.80f - h) / 0.26f, 0f, 1f);
        if (hFade <= 0.001f) return 0f;

        float coastFade = Math.Clamp((sd - 0.08f) / 0.18f, 0f, 1f);
        float edge = 1f - Math.Clamp((best - (bestMajor ? 0.45f : 0.40f)) / (bestMajor ? 0.55f : 0.60f), 0f, 1f);
        edge = edge * edge * (3f - 2f * edge);
        return edge * hFade * coastFade;
    }

    public static float SampleBathymetry(float x, float z)
    {
        float sd = SampleCoastSignedDist(x, z);
        if (sd >= 0f) return 1f;
        return Math.Clamp(MathF.Exp(sd * 0.26f), 0.0f, 0.98f);
    }

    public static float SampleRiverDist(float x, float z)
    {
        float best = 99f;
        foreach (var r in Rivers)
            best = MathF.Min(best, SegDist(x, z, r.AX, r.AZ, r.BX, r.BZ));
        return best;
    }

    public static float SampleRoadDist(float x, float z)
    {
        float best = 99f;
        foreach (var (aId, bId) in RoadLinks)
        {
            var a = GetCity(aId);
            var b = GetCity(bId);
            if (a.IsPort && b.IsPort && !IsLand((a.X + b.X) * 0.5f, (a.Z + b.Z) * 0.5f)) continue;
            best = MathF.Min(best, SegDist(x, z, a.X, a.Z, b.X, b.Z));
        }
        return best;
    }

    public static EuropeTerrainKind SampleTerrainKind(float x, float z)
    {
        if (!IsLand(x, z)) return EuropeTerrainKind.Sea;
        float h = SampleHeight(x, z);
        if (SampleRiverDist(x, z) < 0.38f && h < 0.72f) return EuropeTerrainKind.River;
        if (h > 1.15f) return EuropeTerrainKind.Mountain;
        if (h > 0.62f) return EuropeTerrainKind.Hills;
        float forestNoise = MathF.Sin(x * 0.42f + 1.1f) * MathF.Cos(z * 0.39f - 0.5f);
        if (forestNoise > 0.30f && h > 0.28f) return EuropeTerrainKind.Forest;
        return EuropeTerrainKind.Plains;
    }

    public static float RidgedFbm(float x, float z, int octaves = 3)
    {
        float sum = 0f;
        float amp = 0.55f;
        float norm = 0f;
        float fx = x, fz = z;
        for (int i = 0; i < octaves; i++)
        {
            float n = ValueNoise(fx, fz);
            float r = MathF.Pow(1f - MathF.Abs(2f * n - 1f), 1.6f);
            sum += amp * r;
            norm += amp;
            fx *= 2.03f;
            fz *= 2.07f;
            amp *= 0.5f;
        }
        return norm > 0f ? sum / norm : 0f;
    }

    private static float ValueNoise(float x, float z)
    {
        int ix = (int)MathF.Floor(x);
        int iz = (int)MathF.Floor(z);
        float tx = x - ix;
        float tz = z - iz;
        tx = tx * tx * (3f - 2f * tx);
        tz = tz * tz * (3f - 2f * tz);

        float a = Hash2(ix, iz);
        float b = Hash2(ix + 1, iz);
        float c = Hash2(ix, iz + 1);
        float d = Hash2(ix + 1, iz + 1);
        return (a * (1f - tx) + b * tx) * (1f - tz) + (c * (1f - tx) + d * tx) * tz;
    }

    private static float Hash2(int ix, int iz)
    {
        unchecked
        {
            int h = ix * 374761393 + iz * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }
    }

    public static CityDef GetCity(string id) => Cities.First(c => c.Id == id);

    public static CityDef NearestCity(float x, float z) =>
        Cities.OrderBy(c => (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z)).First();

    private static float Gaussian(float x, float z, float cx, float cz, float sx, float sz)
    {
        float dx = (x - cx) / sx;
        float dz = (z - cz) / sz;
        return MathF.Exp(-0.5f * (dx * dx + dz * dz));
    }

    private static float SegDist(float px, float pz, float ax, float az, float bx, float bz) =>
        MathF.Sqrt(SegDistSq(px, pz, ax, az, bx, bz));

    private static float SegDistSq(float px, float pz, float ax, float az, float bx, float bz)
    {
        float dx = bx - ax, dz = bz - az;
        float lenSq = dx * dx + dz * dz;
        if (lenSq < 1e-6f) return (px - ax) * (px - ax) + (pz - az) * (pz - az);
        float t = Math.Clamp(((px - ax) * dx + (pz - az) * dz) / lenSq, 0f, 1f);
        float qx = ax + t * dx - px, qz = az + t * dz - pz;
        return qx * qx + qz * qz;
    }
}
