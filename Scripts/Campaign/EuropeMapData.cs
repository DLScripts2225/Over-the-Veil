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
/// Conformal-scaled 1914 European geography projected via Plate Carrée (cos 49°N) into world space,
/// with a 512x342 precomputed coastal SDF, 9 provinces, 50 geographically anchored cities,
/// 12 Catmull-Rom river corridors, sculpted Alpine/European relief, and city-plinth terrace pads.
/// </summary>
public static class EuropeMapData
{
    public const float MapWidth = 96f;
    public const float MapDepth = 64f;
    public const float HalfW = MapWidth * 0.5f;   // 48
    public const float HalfD = MapDepth * 0.5f;   // 32

    public const float CenterLon = 8.5f;          // °E
    public const float CenterLat = 49.0f;         // °N
    public const float DegLatToZ = 2.65f;
    public const float DegLonToX = 1.74f;         // 2.65 * cos(49°)

    public static (float X, float Z) Geo(float lon, float lat) =>
        ((lon - CenterLon) * DegLonToX, (CenterLat - lat) * DegLatToZ);

    private static float GeoX(float lon) => (lon - CenterLon) * DegLonToX;
    private static float GeoZ(float lat) => (CenterLat - lat) * DegLatToZ;

    private static CityDef MakeCity(
        string id, string name, string provinceId, CampaignFaction faction, CityRole role,
        float lon, float lat,
        bool isCapital = false, bool isFortified = false, bool isPort = false,
        SettlementTier tier = SettlementTier.MajorCity)
    {
        var (x, z) = Geo(lon, lat);
        return new CityDef(id, name, provinceId, faction, role, x, z, isCapital, isFortified, isPort, tier);
    }

    private const int SdfW = 512;
    private const int SdfH = 342;
    private static readonly float[] _coastSdf;

    public static readonly IReadOnlyList<ProvinceDef> Provinces = new ProvinceDef[]
    {
        new("uk_south",     "Southern England",        CampaignFaction.UnitedKingdom,  "london"),
        new("uk_north",     "Northern Britain & Eire", CampaignFaction.UnitedKingdom,  "birmingham"),
        new("fr_north",     "Northern France",         CampaignFaction.France,         "paris"),
        new("fr_south",     "Southern France",         CampaignFaction.France,         "lyon"),
        new("belgium",      "Belgium",                 CampaignFaction.Belgium,        "brussels"),
        new("de_west",      "Rhineland & Bavaria",     CampaignFaction.Germany,        "essen"),
        new("de_prussia",   "Prussia",                 CampaignFaction.Germany,        "berlin"),
        new("ah_west",      "Austria & Bohemia",       CampaignFaction.AustriaHungary, "vienna"),
        new("ah_east",      "Hungary & Galicia",       CampaignFaction.AustriaHungary, "budapest"),
    };

    public static readonly IReadOnlyList<CityDef> Cities = new CityDef[]
    {
        // United Kingdom (lon, lat)
        MakeCity("london",     "London",             "uk_south",   CampaignFaction.UnitedKingdom,  CityRole.Capital,    -0.12f, 51.51f, isCapital: true, isPort: true, tier: SettlementTier.Capital),
        MakeCity("dover",      "Dover",              "uk_south",   CampaignFaction.UnitedKingdom,  CityRole.Port,        1.12f, 51.18f, isFortified: true, isPort: true, tier: SettlementTier.Town),
        MakeCity("cardiff",    "Cardiff",            "uk_south",   CampaignFaction.UnitedKingdom,  CityRole.Industrial, -3.18f, 51.48f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("birmingham", "Birmingham",         "uk_north",   CampaignFaction.UnitedKingdom,  CityRole.Industrial, -1.89f, 52.48f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("manchester", "Manchester",         "uk_north",   CampaignFaction.UnitedKingdom,  CityRole.Port,       -2.24f, 53.48f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("edinburgh",  "Edinburgh",          "uk_north",   CampaignFaction.UnitedKingdom,  CityRole.Port,       -3.19f, 55.95f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("glasgow",    "Glasgow",            "uk_north",   CampaignFaction.UnitedKingdom,  CityRole.Port,       -4.25f, 55.86f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("dublin",     "Dublin",             "uk_north",   CampaignFaction.UnitedKingdom,  CityRole.Farm,       -6.26f, 53.35f, isPort: true, tier: SettlementTier.MajorCity),

        // France (lon, lat)
        MakeCity("paris",      "Paris",              "fr_north",   CampaignFaction.France,         CityRole.Capital,     2.35f, 48.86f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("lille",      "Lille",              "fr_north",   CampaignFaction.France,         CityRole.Industrial,  3.06f, 50.63f, tier: SettlementTier.MajorCity),
        MakeCity("amiens",     "Amiens",             "fr_north",   CampaignFaction.France,         CityRole.Industrial,  2.30f, 49.89f, tier: SettlementTier.MajorCity),
        MakeCity("reims",      "Reims",              "fr_north",   CampaignFaction.France,         CityRole.Fortress,    4.03f, 49.26f, isFortified: true, tier: SettlementTier.Town),
        MakeCity("verdun",     "Verdun",             "fr_north",   CampaignFaction.France,         CityRole.Fortress,    5.38f, 49.16f, isFortified: true, tier: SettlementTier.MajorCity),
        MakeCity("brest",      "Brest",              "fr_north",   CampaignFaction.France,         CityRole.Port,       -4.49f, 48.39f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("rennes",     "Rennes",             "fr_north",   CampaignFaction.France,         CityRole.Farm,       -1.68f, 48.11f, tier: SettlementTier.Town),
        MakeCity("caen",       "Caen",               "fr_north",   CampaignFaction.France,         CityRole.Port,       -0.37f, 49.18f, isPort: true, tier: SettlementTier.Town),
        MakeCity("rouen",      "Rouen",              "fr_north",   CampaignFaction.France,         CityRole.Industrial,  1.10f, 49.44f, tier: SettlementTier.MajorCity),
        MakeCity("le_mans",    "Le Mans",            "fr_north",   CampaignFaction.France,         CityRole.Farm,        0.20f, 48.00f, tier: SettlementTier.Town),
        MakeCity("orleans",    "Orléans",            "fr_north",   CampaignFaction.France,         CityRole.Farm,        1.91f, 47.90f, tier: SettlementTier.Town),
        MakeCity("nancy",      "Nancy",              "fr_north",   CampaignFaction.France,         CityRole.Fortress,    6.18f, 48.69f, isFortified: true, tier: SettlementTier.MajorCity),
        MakeCity("troyes",     "Troyes",             "fr_north",   CampaignFaction.France,         CityRole.Farm,        4.07f, 48.30f, tier: SettlementTier.Town),
        MakeCity("nantes",     "Nantes",             "fr_south",   CampaignFaction.France,         CityRole.Port,       -1.55f, 47.22f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("tours",      "Tours",              "fr_south",   CampaignFaction.France,         CityRole.Farm,        0.69f, 47.39f, tier: SettlementTier.Town),
        MakeCity("bourges",    "Bourges",            "fr_south",   CampaignFaction.France,         CityRole.Industrial,  2.40f, 47.08f, tier: SettlementTier.Town),
        MakeCity("dijon",      "Dijon",              "fr_south",   CampaignFaction.France,         CityRole.Industrial,  5.04f, 47.32f, tier: SettlementTier.MajorCity),
        MakeCity("lyon",       "Lyon",               "fr_south",   CampaignFaction.France,         CityRole.Industrial,  4.84f, 45.76f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("marseille",  "Marseille",          "fr_south",   CampaignFaction.France,         CityRole.Port,        5.37f, 43.52f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("bordeaux",   "Bordeaux",           "fr_south",   CampaignFaction.France,         CityRole.Farm,       -0.58f, 44.84f, isPort: true, tier: SettlementTier.MajorCity),

        // Belgium (lon, lat) — slight spacing nudges keep plinths clear while true to Low Countries
        MakeCity("brussels",   "Brussels",           "belgium",    CampaignFaction.Belgium,        CityRole.Capital,     4.32f, 50.76f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("antwerp",    "Antwerp",            "belgium",    CampaignFaction.Belgium,        CityRole.Port,        4.45f, 51.45f, isFortified: true, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("liege",      "Liège",              "belgium",    CampaignFaction.Belgium,        CityRole.Fortress,    5.65f, 50.64f, isFortified: true, tier: SettlementTier.MajorCity),
        MakeCity("namur",      "Namur",              "belgium",    CampaignFaction.Belgium,        CityRole.Fortress,    4.85f, 50.28f, isFortified: true, tier: SettlementTier.Town),
        MakeCity("ypres",      "Ypres",              "belgium",    CampaignFaction.Belgium,        CityRole.Fortress,    2.45f, 51.02f, isFortified: true, tier: SettlementTier.MajorCity),

        // German Empire (lon, lat)
        MakeCity("berlin",     "Berlin",             "de_prussia", CampaignFaction.Germany,        CityRole.Capital,    13.40f, 52.52f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("hamburg",    "Hamburg",            "de_prussia", CampaignFaction.Germany,        CityRole.Port,        9.99f, 53.55f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("dresden",    "Dresden",            "de_prussia", CampaignFaction.Germany,        CityRole.Industrial, 13.74f, 51.05f, tier: SettlementTier.MajorCity),
        MakeCity("breslau",    "Breslau",            "de_prussia", CampaignFaction.Germany,        CityRole.Industrial, 17.04f, 51.11f, tier: SettlementTier.MajorCity),
        MakeCity("konigsberg", "Königsberg",         "de_prussia", CampaignFaction.Germany,        CityRole.Fortress,   20.51f, 54.71f, isFortified: true, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("essen",      "Essen (Ruhr)",       "de_west",    CampaignFaction.Germany,        CityRole.Industrial,  7.10f, 51.55f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("cologne",    "Cologne",            "de_west",    CampaignFaction.Germany,        CityRole.Fortress,    6.95f, 50.72f, isFortified: true, tier: SettlementTier.MajorCity),
        MakeCity("metz",       "Metz / Strasbourg",  "de_west",    CampaignFaction.Germany,        CityRole.Fortress,    7.20f, 48.95f, isFortified: true, tier: SettlementTier.MajorCity),
        MakeCity("munich",     "Munich",             "de_west",    CampaignFaction.Germany,        CityRole.Industrial, 11.58f, 48.14f, tier: SettlementTier.MajorCity),

        // Austria-Hungary (lon, lat)
        MakeCity("vienna",     "Vienna",             "ah_west",    CampaignFaction.AustriaHungary, CityRole.Capital,    16.37f, 48.21f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("prague",     "Prague",             "ah_west",    CampaignFaction.AustriaHungary, CityRole.Industrial, 14.44f, 50.08f, tier: SettlementTier.MajorCity),
        MakeCity("graz",       "Graz",               "ah_west",    CampaignFaction.AustriaHungary, CityRole.Farm,       15.44f, 47.07f, tier: SettlementTier.Town),
        MakeCity("trieste",    "Trieste",            "ah_west",    CampaignFaction.AustriaHungary, CityRole.Port,       13.78f, 45.65f, isPort: true, tier: SettlementTier.MajorCity),
        MakeCity("budapest",   "Budapest",           "ah_east",    CampaignFaction.AustriaHungary, CityRole.Farm,       19.04f, 47.50f, isCapital: true, tier: SettlementTier.Capital),
        MakeCity("krakow",     "Kraków",             "ah_east",    CampaignFaction.AustriaHungary, CityRole.Fortress,   19.94f, 50.06f, isFortified: true, tier: SettlementTier.MajorCity),
        MakeCity("lemberg",    "Lemberg (Lviv)",     "ah_east",    CampaignFaction.AustriaHungary, CityRole.Fortress,   24.03f, 49.84f, isFortified: true, tier: SettlementTier.MajorCity),
        MakeCity("sarajevo",   "Sarajevo",           "ah_east",    CampaignFaction.AustriaHungary, CityRole.Fortress,   18.41f, 43.86f, isFortified: true, tier: SettlementTier.MajorCity),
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
        ("paris", "reims"), ("reims", "verdun"), ("paris", "lyon"),
        ("brest", "rennes"), ("rennes", "caen"), ("rennes", "le_mans"), ("rennes", "nantes"),
        ("caen", "rouen"), ("caen", "le_mans"), ("rouen", "paris"), ("rouen", "amiens"),
        ("le_mans", "paris"), ("le_mans", "tours"),
        ("nantes", "tours"), ("nantes", "bordeaux"),
        ("tours", "orleans"), ("tours", "bourges"), ("tours", "bordeaux"),
        ("orleans", "paris"), ("orleans", "bourges"), ("bourges", "lyon"),
        ("paris", "troyes"), ("reims", "troyes"), ("troyes", "dijon"), ("troyes", "nancy"),
        ("verdun", "nancy"), ("nancy", "metz"), ("nancy", "dijon"), ("dijon", "lyon"),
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

    // 12 major European river control-point polylines in (lon, lat), evaluated via Catmull-Rom splines
    private static readonly (bool Major, (float Lon, float Lat)[] Control)[] RiverControlDefs =
    {
        // Thames
        (false, new[] { (-2.0f, 51.7f), (-1.1f, 51.55f), (-0.4f, 51.45f), (-0.12f, 51.51f), (0.85f, 51.52f) }),
        // Seine (Burgundy -> Troyes -> Paris -> Rouen -> Le Havre)
        (true, new[] { (4.7f, 47.7f), (4.07f, 48.30f), (2.9f, 48.55f), (2.35f, 48.86f), (1.7f, 49.1f), (1.10f, 49.44f), (0.25f, 49.46f) }),
        // Somme
        (false, new[] { (3.2f, 49.9f), (2.65f, 49.92f), (2.30f, 49.89f), (1.8f, 50.1f), (1.52f, 50.2f) }),
        // Loire (Massif Central -> Orléans bend -> Tours -> Nantes -> Atlantic)
        (false, new[] { (4.1f, 45.2f), (3.4f, 46.5f), (2.6f, 47.4f), (1.91f, 47.90f), (0.69f, 47.39f), (-0.6f, 47.35f), (-1.55f, 47.22f), (-2.3f, 47.28f) }),
        // Rhône (Swiss Alps -> Lyon -> Avignon -> Mediterranean)
        (true, new[] { (7.8f, 46.5f), (6.3f, 46.2f), (5.3f, 45.85f), (4.84f, 45.76f), (4.88f, 44.6f), (4.75f, 43.7f), (4.85f, 43.35f) }),
        // Meuse (Vosges -> Verdun -> Sedan -> Namur -> Liège -> Dutch delta)
        (true, new[] { (5.7f, 48.1f), (5.5f, 48.7f), (5.38f, 49.16f), (4.95f, 49.75f), (4.85f, 50.28f), (5.65f, 50.64f), (5.8f, 51.3f), (4.5f, 51.8f) }),
        // Rhine (Swiss Alps -> Basel -> Strasbourg -> Mainz -> Cologne -> Ruhr -> Rotterdam)
        (true, new[] { (9.1f, 46.6f), (7.6f, 47.55f), (7.75f, 48.58f), (8.4f, 49.5f), (7.9f, 50.0f), (6.95f, 50.72f), (6.75f, 51.45f), (5.8f, 51.9f), (4.2f, 52.0f) }),
        // Elbe (Bohemia -> Dresden -> Magdeburg -> Hamburg -> North Sea)
        (true, new[] { (15.6f, 50.4f), (14.5f, 50.55f), (13.74f, 51.05f), (12.1f, 51.85f), (11.6f, 52.2f), (10.5f, 53.3f), (9.99f, 53.55f), (8.6f, 53.9f) }),
        // Danube (Black Forest -> Regensburg -> Passau -> Vienna -> Budapest bend -> Belgrade -> Lower Danube)
        (true, new[] { (8.2f, 48.0f), (10.0f, 48.4f), (12.1f, 49.0f), (13.45f, 48.58f), (15.0f, 48.2f), (16.37f, 48.21f), (18.2f, 47.8f), (19.04f, 47.50f), (19.0f, 45.8f), (20.45f, 44.82f), (22.8f, 44.1f), (26.0f, 44.0f) }),
        // Oder
        (false, new[] { (18.1f, 49.8f), (17.04f, 51.11f), (15.3f, 52.0f), (14.55f, 52.75f), (14.55f, 53.55f) }),
        // Vistula (Carpathians -> Kraków -> Warsaw -> Toruń -> Gulf of Danzig)
        (true, new[] { (19.1f, 49.7f), (19.94f, 50.06f), (21.5f, 50.9f), (21.01f, 52.23f), (18.6f, 53.0f), (18.9f, 54.35f) }),
        // Po (Piedmont -> Turin/Milan -> Po Delta / Adriatic)
        (true, new[] { (7.4f, 44.8f), (8.8f, 45.1f), (10.0f, 45.05f), (11.5f, 44.9f), (12.45f, 44.95f) }),
    };

    // High-detail real European landmass polygons in (lon, lat), projected via Geo(lon, lat)
    private static readonly (float Lon, float Lat)[][] LandPolygonsLonLat =
    {
        // Continental Europe (Iberia -> France -> Low Countries -> Jutland -> Baltic -> Russia -> Balkans -> Italy -> Riviera)
        new[]
        {
            (-10.0f, 36.0f), (-9.8f, 41.0f), (-9.2f, 42.9f), (-8.4f, 43.4f), (-6.8f, 43.6f),
            (-4.2f, 43.4f), (-1.8f, 43.4f), (-1.3f, 44.1f), (-1.2f, 45.0f), (-1.0f, 45.6f),
            (-1.2f, 46.3f), (-2.1f, 47.0f), (-2.3f, 47.3f), (-3.1f, 47.6f), (-4.0f, 47.8f),
            (-4.7f, 48.0f), (-4.8f, 48.45f), (-4.1f, 48.7f), (-2.9f, 48.7f), (-2.0f, 48.65f),
            (-1.6f, 48.8f), (-1.9f, 49.5f), (-1.6f, 49.72f), (-1.1f, 49.55f), (-0.4f, 49.35f),
            ( 0.1f, 49.48f), ( 0.4f, 49.75f), ( 1.4f, 50.15f), ( 1.6f, 50.7f), ( 1.85f, 50.95f),
            ( 2.4f, 51.05f), ( 3.2f, 51.35f), ( 3.6f, 51.55f), ( 4.1f, 51.9f), ( 4.6f, 52.5f),
            ( 4.9f, 52.95f), ( 5.5f, 53.3f), ( 6.9f, 53.45f), ( 7.9f, 53.65f), ( 8.55f, 53.85f),
            ( 8.9f, 54.4f), ( 8.6f, 55.0f), ( 8.2f, 55.6f), ( 8.2f, 56.5f), ( 8.9f, 57.1f),
            ( 9.9f, 57.5f), (10.6f, 57.75f), (10.5f, 57.1f), (10.9f, 56.4f), (10.3f, 55.6f),
            ( 9.9f, 54.9f), (10.3f, 54.4f), (11.1f, 54.2f), (12.2f, 54.35f), (13.4f, 54.45f),
            (14.3f, 53.95f), (15.5f, 54.15f), (16.9f, 54.55f), (18.4f, 54.75f), (18.9f, 54.35f),
            (19.9f, 54.6f), (20.9f, 55.0f), (21.1f, 55.7f), (21.2f, 56.6f), (22.0f, 57.4f),
            (23.2f, 57.6f), (24.0f, 57.0f), (24.4f, 58.1f), (23.7f, 59.0f), (25.5f, 59.5f),
            (28.0f, 59.9f), (36.5f, 61.5f), (36.5f, 36.0f), (27.5f, 36.0f), (23.8f, 38.0f),
            (21.2f, 39.2f), (19.9f, 40.5f), (19.3f, 41.8f), (18.3f, 42.6f), (16.8f, 43.3f),
            (15.5f, 44.1f), (14.5f, 45.0f), (13.7f, 45.1f), (13.5f, 45.55f), (13.7f, 45.75f),
            (12.8f, 45.6f), (12.3f, 45.3f), (12.5f, 44.8f), (12.7f, 44.0f), (13.8f, 43.5f),
            (14.5f, 42.4f), (15.9f, 41.9f), (16.9f, 41.2f), (18.4f, 40.2f), (17.9f, 39.9f),
            (17.1f, 40.4f), (16.4f, 39.7f), (16.6f, 38.6f), (15.7f, 38.0f), (15.6f, 39.0f),
            (14.8f, 40.0f), (14.2f, 40.8f), (12.7f, 41.5f), (11.8f, 42.1f), (10.5f, 43.0f),
            (10.3f, 43.7f), ( 9.7f, 44.15f), ( 8.9f, 44.4f), ( 7.9f, 43.85f), ( 7.2f, 43.65f),
            ( 6.6f, 43.25f), ( 5.5f, 43.25f), ( 4.8f, 43.4f), ( 3.7f, 43.4f), ( 3.1f, 42.8f),
            ( 3.2f, 42.1f), ( 2.2f, 41.3f), ( 0.8f, 40.7f), (-0.3f, 39.5f), (-0.4f, 38.0f),
            (-2.0f, 36.5f), (-5.6f, 36.0f),
        },
        // Great Britain (~58 vertices: Cornwall, Devon, Dorset, Kent, East Anglia, Wash, Scotland, Wales, Bristol Channel)
        new[]
        {
            (-5.70f, 50.08f), (-5.20f, 49.98f), (-4.70f, 50.28f), (-4.15f, 50.32f), (-3.50f, 50.45f),
            (-3.00f, 50.65f), (-2.45f, 50.56f), (-1.90f, 50.70f), (-1.30f, 50.72f), (-0.65f, 50.78f),
            ( 0.25f, 50.78f), ( 0.90f, 50.98f), ( 1.42f, 51.16f), ( 1.44f, 51.38f), ( 0.95f, 51.42f),
            ( 0.72f, 51.55f), ( 1.15f, 51.82f), ( 1.65f, 52.20f), ( 1.78f, 52.68f), ( 1.25f, 52.96f),
            ( 0.45f, 52.92f), ( 0.12f, 52.88f), ( 0.05f, 53.15f), ( 0.15f, 53.55f), (-0.10f, 54.08f),
            (-0.75f, 54.52f), (-1.25f, 54.82f), (-1.52f, 55.28f), (-1.85f, 55.72f), (-2.45f, 56.02f),
            (-2.95f, 56.05f), (-2.65f, 56.38f), (-2.30f, 56.78f), (-1.85f, 57.32f), (-2.10f, 57.68f),
            (-3.25f, 57.68f), (-3.95f, 57.88f), (-3.40f, 58.28f), (-3.10f, 58.62f), (-3.85f, 58.60f),
            (-4.95f, 58.55f), (-5.25f, 57.95f), (-5.65f, 57.45f), (-5.95f, 56.78f), (-5.55f, 56.15f),
            (-5.65f, 55.38f), (-4.95f, 55.25f), (-4.55f, 55.58f), (-4.95f, 54.85f), (-4.25f, 54.78f),
            (-3.55f, 54.72f), (-3.35f, 54.15f), (-3.00f, 53.80f), (-3.12f, 53.40f), (-3.85f, 53.30f),
            (-4.58f, 53.20f), (-4.42f, 52.85f), (-4.05f, 52.52f), (-4.50f, 52.10f), (-5.22f, 51.85f),
            (-4.85f, 51.62f), (-3.95f, 51.55f), (-3.10f, 51.42f), (-2.80f, 51.55f), (-3.45f, 51.20f),
            (-4.15f, 51.18f), (-4.80f, 50.82f), (-5.32f, 50.35f),
        },
        // Ireland (~32 vertices: Kerry/Dingle/Cork/Wexford/Dublin/Antrim/Donegal/Mayo/Galway)
        new[]
        {
            (-10.15f, 51.55f), (-9.45f, 51.52f), (-8.65f, 51.78f), (-7.75f, 52.00f), (-6.95f, 52.18f),
            (-6.32f, 52.25f), (-6.12f, 52.72f), (-6.05f, 53.18f), (-6.15f, 53.42f), (-6.28f, 53.82f),
            (-6.05f, 54.18f), (-5.48f, 54.45f), (-5.75f, 54.82f), (-6.12f, 55.22f), (-6.85f, 55.28f),
            (-7.35f, 55.38f), (-7.85f, 55.20f), (-8.52f, 54.98f), (-8.72f, 54.60f), (-8.45f, 54.35f),
            (-9.25f, 54.28f), (-10.05f, 54.20f), (-10.10f, 53.85f), (-9.75f, 53.65f), (-10.15f, 53.42f),
            (-9.65f, 53.25f), (-9.05f, 53.18f), (-9.55f, 52.72f), (-9.88f, 52.52f), (-9.65f, 52.22f),
            (-10.35f, 52.12f), (-10.22f, 51.82f),
        },
        // Corsica
        new[]
        {
            (8.6f, 42.3f), (9.35f, 42.95f), (9.55f, 42.2f), (9.25f, 41.4f), (8.8f, 41.6f),
        },
        // Sardinia
        new[]
        {
            (8.3f, 40.9f), (9.5f, 41.2f), (9.8f, 40.0f), (9.5f, 39.1f), (8.4f, 39.0f), (8.1f, 40.0f),
        },
        // Sicily
        new[]
        {
            (12.5f, 37.9f), (15.5f, 38.25f), (15.1f, 36.7f), (13.3f, 37.1f),
        },
        // Zealand (Denmark)
        new[]
        {
            (11.1f, 55.6f), (12.2f, 56.1f), (12.65f, 55.6f), (12.2f, 55.0f), (11.3f, 55.15f),
        },
        // Funen (Denmark)
        new[]
        {
            (9.8f, 55.35f), (10.65f, 55.55f), (10.75f, 55.05f), (10.0f, 55.05f),
        },
        // Southern Scandinavia (Norway / Skagerrak / Kattegat / Southern Sweden)
        new[]
        {
            (4.6f, 61.8f), (5.0f, 59.5f), (6.5f, 58.1f), (8.4f, 58.3f), (10.5f, 59.4f),
            (11.4f, 58.8f), (12.1f, 57.5f), (12.9f, 56.2f), (13.0f, 55.4f), (14.4f, 55.4f),
            (16.0f, 56.2f), (17.0f, 57.5f), (18.5f, 59.2f), (20.5f, 61.8f),
        },
        // Gotland
        new[]
        {
            (18.2f, 57.0f), (18.8f, 57.9f), (19.0f, 57.5f), (18.5f, 56.95f),
        },
        // Isle of Man
        new[]
        {
            (-4.72f, 54.08f), (-4.42f, 54.40f), (-4.32f, 54.25f), (-4.62f, 54.04f),
        },
    };

    private sealed record RiverChain(bool Major, float MinX, float MaxX, float MinZ, float MaxZ, (float X, float Z)[] Points);
    private sealed record CityPad(float X, float Z, float FlatR, float BlendR, float BaseY);

    private static readonly RiverChain[] _riverChains;
    private static readonly (bool Major, (float X, float Z)[] Points)[] _riverPolylines;
    private static readonly (float AX, float AZ, float BX, float BZ, bool Major)[] _riverSegments;
    private static readonly CityPad[] _cityPads;
    private static readonly (float X, float Z)[][] LandPolygons;

    static EuropeMapData()
    {
        // Project (lon, lat) polygons into world space
        LandPolygons = new (float X, float Z)[LandPolygonsLonLat.Length][];
        for (int p = 0; p < LandPolygonsLonLat.Length; p++)
        {
            var src = LandPolygonsLonLat[p];
            var dst = new (float X, float Z)[src.Length];
            for (int i = 0; i < src.Length; i++)
                dst[i] = Geo(src[i].Lon, src[i].Lat);
            LandPolygons[p] = dst;
        }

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

        // Evaluate Catmull-Rom splines for all 12 European rivers
        var chains = new List<RiverChain>(RiverControlDefs.Length);
        var polylines = new List<(bool Major, (float X, float Z)[] Points)>(RiverControlDefs.Length);
        var segments = new List<(float AX, float AZ, float BX, float BZ, bool Major)>();
        const int subdivsPerSpan = 8;

        foreach (var (major, ctrlLonLat) in RiverControlDefs)
        {
            var ctrlWorld = new (float X, float Z)[ctrlLonLat.Length];
            for (int i = 0; i < ctrlLonLat.Length; i++)
                ctrlWorld[i] = Geo(ctrlLonLat[i].Lon, ctrlLonLat[i].Lat);

            var pts = EvaluateCatmullRom(ctrlWorld, subdivsPerSpan);
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < pts.Length; i++)
            {
                if (pts[i].X < minX) minX = pts[i].X;
                if (pts[i].X > maxX) maxX = pts[i].X;
                if (pts[i].Z < minZ) minZ = pts[i].Z;
                if (pts[i].Z > maxZ) maxZ = pts[i].Z;
                if (i > 0)
                    segments.Add((pts[i - 1].X, pts[i - 1].Z, pts[i].X, pts[i].Z, major));
            }
            chains.Add(new RiverChain(major, minX, maxX, minZ, maxZ, pts));
            polylines.Add((major, pts));
        }

        _riverChains = chains.ToArray();
        _riverPolylines = polylines.ToArray();
        _riverSegments = segments.ToArray();

        // Precompute subtle level terrace pads beneath each city plinth
        _cityPads = new CityPad[Cities.Count];
        for (int i = 0; i < Cities.Count; i++)
        {
            var c = Cities[i];
            float flatR = c.Tier switch
            {
                SettlementTier.Capital => 0.78f,
                SettlementTier.MajorCity => 0.62f,
                _ => 0.48f,
            };
            float blendR = flatR + 0.48f;
            float baseY = MathF.Max(0.11f, SampleRawHeight(c.X, c.Z));
            _cityPads[i] = new CityPad(c.X, c.Z, flatR, blendR, baseY);
        }
    }

    private static (float X, float Z)[] EvaluateCatmullRom((float X, float Z)[] ctrl, int subdivsPerSpan)
    {
        int n = ctrl.Length;
        var outPts = new List<(float X, float Z)>((n - 1) * subdivsPerSpan + 1);
        for (int i = 0; i < n - 1; i++)
        {
            var p0 = ctrl[Math.Max(0, i - 1)];
            var p1 = ctrl[i];
            var p2 = ctrl[i + 1];
            var p3 = ctrl[Math.Min(n - 1, i + 2)];

            int count = i == n - 2 ? subdivsPerSpan + 1 : subdivsPerSpan;
            for (int s = 0; s < count; s++)
            {
                float t = (float)s / subdivsPerSpan;
                float t2 = t * t;
                float t3 = t2 * t;
                float x = 0.5f * ((2f * p1.X)
                    + (-p0.X + p2.X) * t
                    + (2f * p0.X - 5f * p1.X + 4f * p2.X - p3.X) * t2
                    + (-p0.X + 3f * p1.X - 3f * p2.X + p3.X) * t3);
                float z = 0.5f * ((2f * p1.Z)
                    + (-p0.Z + p2.Z) * t
                    + (2f * p0.Z - 5f * p1.Z + 4f * p2.Z - p3.Z) * t2
                    + (-p0.Z + 3f * p1.Z - 3f * p2.Z + p3.Z) * t3);
                outPts.Add((x, z));
            }
        }
        return outPts.ToArray();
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

        // Subtle coastal detail modulation (keeps real peninsulas crisp and recognizable)
        float n1 = MathF.Sin(x * 0.92f + z * 0.67f) * MathF.Cos(z * 1.05f - x * 0.52f);
        float n2 = (ValueNoise(x * 1.25f + 13.7f, z * 1.25f - 7.3f) - 0.5f) * 2f;
        return sd + n1 * 0.09f + n2 * 0.08f;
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
        float h = SampleRawHeight(x, z);
        float sd = SampleCoastSignedDist(x, z);
        if (sd <= 0f) return h;

        // Evaluate city-plinth terrace pad (nearest pad wins inside FlatR so close cities stay perfectly level)
        float bestFlatDistSq = float.MaxValue;
        float bestFlatY = h;
        bool insideFlat = false;
        for (int i = 0; i < _cityPads.Length; i++)
        {
            var pad = _cityPads[i];
            float dx = x - pad.X;
            float dz = z - pad.Z;
            float dSq = dx * dx + dz * dz;
            if (dSq >= pad.BlendR * pad.BlendR) continue;
            if (dSq <= pad.FlatR * pad.FlatR)
            {
                if (dSq < bestFlatDistSq)
                {
                    bestFlatDistSq = dSq;
                    bestFlatY = pad.BaseY;
                    insideFlat = true;
                }
                continue;
            }
            if (insideFlat) continue;
            float dist = MathF.Sqrt(dSq);
            float u = Math.Clamp((pad.BlendR - dist) / (pad.BlendR - pad.FlatR), 0f, 1f);
            float t = u * u * (3f - 2f * u);
            h += (pad.BaseY - h) * t;
        }
        if (insideFlat) h = bestFlatY;
        return MathF.Max(0.08f, h);
    }

    private static float GeoGaussian(float x, float z, float lon, float lat, float sLon, float sLat)
    {
        float cx = GeoX(lon);
        float cz = GeoZ(lat);
        float sx = sLon * DegLonToX;
        float sz = sLat * DegLatToZ;
        return Gaussian(x, z, cx, cz, sx, sz);
    }

    private static float SampleRawHeight(float x, float z)
    {
        float sd = SampleCoastSignedDist(x, z);
        if (sd <= 0f) return 0f;

        float coast = Math.Clamp(sd / 1.9f, 0f, 1f);
        float ridge = RidgedFbm(x * 0.54f, z * 0.54f, 4);
        float fineRidge = RidgedFbm(x * 1.15f + 3.1f, z * 1.15f - 2.4f, 3);
        float sharpRidge = MathF.Pow(Math.Clamp(ridge, 0f, 1f), 1.45f);
        float relief = 0f;

        // Alps: dramatic sculpted multi-peak arc from Maritime Alps to Austrian Alps
        float alpsEnv = GeoGaussian(x, z,  7.2f, 44.5f, 1.3f, 0.8f) * 0.72f
                      + GeoGaussian(x, z,  7.0f, 45.9f, 1.6f, 0.85f) * 1.15f
                      + GeoGaussian(x, z,  8.6f, 46.6f, 2.2f, 0.80f) * 1.25f
                      + GeoGaussian(x, z, 11.4f, 46.8f, 2.2f, 0.80f) * 1.20f
                      + GeoGaussian(x, z, 13.8f, 47.1f, 1.8f, 0.75f) * 0.95f;
        float alpsHeight = MathF.Min(2.75f, alpsEnv * (0.20f + 1.65f * sharpRidge + 0.60f * fineRidge));
        // Subtle Alpine pass carvings (Mont Cenis, Gotthard, Brenner)
        float passes = 1f
            - 0.36f * GeoGaussian(x, z,  7.0f, 45.25f, 0.45f, 0.45f)
            - 0.40f * GeoGaussian(x, z,  8.6f, 46.55f, 0.42f, 0.50f)
            - 0.38f * GeoGaussian(x, z, 11.5f, 47.00f, 0.45f, 0.50f);
        relief += alpsHeight * passes;

        // Pyrenees
        relief += 1.85f * GeoGaussian(x, z, 0.6f, 42.75f, 2.6f, 0.55f) * (0.25f + 1.35f * sharpRidge);

        // Carpathians (crescent arc)
        float carpEnv = GeoGaussian(x, z, 19.6f, 49.2f, 1.6f, 0.65f) * 0.85f
                      + GeoGaussian(x, z, 23.2f, 48.6f, 1.9f, 0.90f) * 1.10f
                      + GeoGaussian(x, z, 25.4f, 46.2f, 1.4f, 1.60f) * 1.00f;
        relief += MathF.Min(1.75f, carpEnv * (0.25f + 1.30f * sharpRidge));

        // Massif Central (France)
        relief += 1.05f * GeoGaussian(x, z, 3.3f, 45.1f, 1.55f, 0.95f) * (0.35f + 0.90f * ridge);

        // Vosges & Jura
        relief += 0.95f * GeoGaussian(x, z, 6.95f, 48.05f, 0.65f, 0.78f) * (0.70f + 0.40f * ridge);
        relief += 0.92f * GeoGaussian(x, z, 6.10f, 46.80f, 0.75f, 0.72f) * (0.72f + 0.38f * ridge);

        // Ardennes / Eifel
        relief += 0.72f * GeoGaussian(x, z, 5.6f, 50.1f, 1.25f, 0.62f) * (0.75f + 0.32f * ridge);

        // Black Forest, Harz & Central German Uplands (Hesse, Thuringia, Bavarian Forest)
        relief += 0.86f * GeoGaussian(x, z,  8.2f, 48.2f, 0.75f, 0.85f) * (0.74f + 0.36f * ridge);
        relief += 0.70f * GeoGaussian(x, z, 10.6f, 51.75f, 1.05f, 0.50f) * (0.78f + 0.26f * ridge);
        relief += 0.72f * GeoGaussian(x, z,  9.8f, 50.5f, 1.65f, 0.75f) * (0.76f + 0.28f * ridge);
        relief += 0.82f * GeoGaussian(x, z, 13.0f, 49.0f, 1.25f, 0.65f) * (0.74f + 0.34f * ridge);

        // Apennines (Italian spine)
        relief += 1.05f * GeoGaussian(x, z, 10.8f, 44.1f, 1.15f, 0.65f) * (0.68f + 0.44f * ridge);
        relief += 1.10f * GeoGaussian(x, z, 13.3f, 42.6f, 1.05f, 1.10f) * (0.68f + 0.44f * ridge);
        relief += 0.96f * GeoGaussian(x, z, 15.6f, 40.5f, 0.95f, 1.05f) * (0.68f + 0.42f * ridge);

        // Dinaric Alps & Bohemian uplands
        relief += 1.25f * GeoGaussian(x, z, 17.5f, 43.8f, 2.2f, 1.1f) * (0.66f + 0.54f * ridge);
        relief += 0.68f * GeoGaussian(x, z, 14.3f, 50.0f, 2.1f, 0.95f) * (0.78f + 0.24f * ridge);

        // Scottish Highlands, Welsh Mountains & Pennines
        relief += 1.32f * GeoGaussian(x, z, -4.4f, 57.1f, 1.45f, 1.10f) * (0.30f + 1.05f * sharpRidge);
        relief += 0.78f * GeoGaussian(x, z, -3.7f, 52.3f, 0.85f, 0.75f) * (0.74f + 0.36f * ridge);
        relief += 0.66f * GeoGaussian(x, z, -2.1f, 54.0f, 0.70f, 1.10f) * (0.76f + 0.30f * ridge);

        // Brittany & Normandy gentle hills
        relief += 0.22f * GeoGaussian(x, z, -2.8f, 48.2f, 1.2f, 0.45f);
        // Flanders / Picardy gentle ridges
        relief += 0.16f * GeoGaussian(x, z, 2.4f, 50.2f, 1.3f, 0.6f);

        // Gentle terrain undulation
        relief += 0.10f * (MathF.Sin(x * 0.28f) * MathF.Cos(z * 0.32f) + 0.5f * MathF.Sin(x * 0.55f - z * 0.45f));

        // Taper elevation cleanly near coastlines
        float h = 0.13f + MathF.Max(0f, relief) * coast;

        // Flatten Hungarian / Danube basin & Po Valley
        float danubeBasin = GeoGaussian(x, z, 20.0f, 46.8f, 2.4f, 1.25f);
        h = h * (1f - danubeBasin * 0.58f) + 0.19f * (danubeBasin * 0.58f);
        float poBasin = GeoGaussian(x, z, 10.2f, 45.1f, 2.4f, 0.55f);
        h = h * (1f - poBasin * 0.62f) + 0.17f * (poBasin * 0.62f);

        // Carve gentle river valleys on lowlands/gentle hills (above ocean plane)
        float rDist = SampleRiverDist(x, z);
        if (rDist < 1.15f && h < 0.90f)
        {
            float riverMask = Math.Clamp((0.90f - h) / 0.30f, 0f, 1f);
            float valley = (1f - rDist / 1.15f) * 0.16f * riverMask;
            float channel = rDist < 0.36f ? (1f - rDist / 0.36f) * 0.055f * riverMask : 0f;
            h = MathF.Max(0.098f, h - valley - channel);
        }

        return MathF.Max(0.08f, h);
    }

    public static IReadOnlyList<(bool Major, (float X, float Z)[] Points)> RiverPolylines => _riverPolylines;

    public static IReadOnlyList<(float AX, float AZ, float BX, float BZ, bool Major)> RiverSegments => _riverSegments;

    /// <summary>Returns smooth 0..1 mask inside carved river water channels on land.</summary>
    public static float SampleRiverChannelMask(float x, float z)
    {
        float sd = SampleCoastSignedDist(x, z);
        if (sd < 0.08f) return 0f;

        float best = 99f;
        bool bestMajor = false;
        const float margin = 0.45f;
        for (int c = 0; c < _riverChains.Length; c++)
        {
            var ch = _riverChains[c];
            if (x < ch.MinX - margin || x > ch.MaxX + margin || z < ch.MinZ - margin || z > ch.MaxZ + margin)
                continue;
            float denom = ch.Major ? 0.24f : 0.17f;
            var pts = ch.Points;
            for (int i = 1; i < pts.Length; i++)
            {
                float d = SegDist(x, z, pts[i - 1].X, pts[i - 1].Z, pts[i].X, pts[i].Z);
                float normalized = d / denom;
                if (normalized < best)
                {
                    best = normalized;
                    bestMajor = ch.Major;
                }
            }
        }
        if (best >= 1.0f) return 0f;

        float h = SampleHeight(x, z);
        float hFade = Math.Clamp((0.85f - h) / 0.28f, 0f, 1f);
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
        return Math.Clamp(MathF.Exp(sd * 0.30f), 0.0f, 0.98f);
    }

    public static float SampleRiverDist(float x, float z)
    {
        float bestSq = 99f * 99f;
        const float margin = 1.25f;
        for (int c = 0; c < _riverChains.Length; c++)
        {
            var ch = _riverChains[c];
            if (x < ch.MinX - margin || x > ch.MaxX + margin || z < ch.MinZ - margin || z > ch.MaxZ + margin)
                continue;
            var pts = ch.Points;
            for (int i = 1; i < pts.Length; i++)
            {
                float dSq = SegDistSq(x, z, pts[i - 1].X, pts[i - 1].Z, pts[i].X, pts[i].Z);
                if (dSq < bestSq) bestSq = dSq;
            }
        }
        return MathF.Sqrt(bestSq);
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
        if (SampleRiverDist(x, z) < 0.32f && h < 0.72f) return EuropeTerrainKind.River;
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
