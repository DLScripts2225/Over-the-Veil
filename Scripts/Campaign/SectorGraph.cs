namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public readonly record struct SectorPoint(float X, float Z)
{
    public float DistanceTo(SectorPoint other)
    {
        float dx = X - other.X;
        float dz = Z - other.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}

public sealed class Sector
{
    public string Id { get; }
    public string Name { get; }
    public SectorPoint Position { get; }
    public Alliance Owner { get; set; }
    public int ReqIncome { get; }
    public int AetherIncome { get; }
    public IReadOnlyList<string> Neighbors { get; }

    public Sector(string id, string name, SectorPoint position, Alliance owner, int reqIncome, int aetherIncome, string[] neighbors)
    {
        Id = id;
        Name = name;
        Position = position;
        Owner = owner;
        ReqIncome = reqIncome;
        AetherIncome = aetherIncome;
        Neighbors = neighbors;
    }
}

/// <summary>Western Front campaign graph (9 connected sectors).</summary>
public sealed class SectorGraph
{
    private readonly Dictionary<string, Sector> _byId;
    public IReadOnlyList<Sector> All { get; }

    public SectorGraph()
    {
        All = new Sector[]
        {
            new("flanders", "Flanders / Ypres", new(-10f, -8f), Alliance.Entente, 120, 8, new[] { "artois", "picardy", "ardennes" }),
            new("artois",   "Artois",           new(-11f, -2f), Alliance.Entente, 100, 6, new[] { "flanders", "picardy" }),
            new("picardy",  "Picardy / Somme",  new(-5f,  -2f), Alliance.Entente, 130, 8, new[] { "flanders", "artois", "marne", "ardennes" }),
            new("marne",    "Marne",            new(-6f,   5f), Alliance.Entente, 140, 10, new[] { "picardy", "champagne" }),
            new("champagne","Champagne",        new(0f,    4f), Alliance.Entente, 120, 8, new[] { "picardy", "marne", "verdun", "ardennes" }),
            new("ardennes", "Ardennes",         new(2f,   -4f), Alliance.CentralPowers, 110, 10, new[] { "flanders", "picardy", "champagne", "verdun", "rhineland" }),
            new("verdun",   "Verdun",           new(6f,    2f), Alliance.CentralPowers, 135, 12, new[] { "champagne", "ardennes", "alsace", "rhineland" }),
            new("alsace",   "Alsace-Lorraine",  new(9f,    7f), Alliance.CentralPowers, 125, 10, new[] { "verdun", "rhineland" }),
            new("rhineland","Rhineland",        new(12f,  -2f), Alliance.CentralPowers, 150, 14, new[] { "ardennes", "verdun", "alsace" }),
        };
        _byId = All.ToDictionary(s => s.Id);
    }

    public Sector Get(string id) => _byId[id];

    public bool AreConnected(string a, string b) =>
        _byId.TryGetValue(a, out var sec) && sec.Neighbors.Contains(b);

    public IEnumerable<(Sector A, Sector B)> Edges()
    {
        var seen = new HashSet<(string, string)>();
        foreach (var s in All)
        {
            foreach (var nId in s.Neighbors)
            {
                var key = string.CompareOrdinal(s.Id, nId) < 0 ? (s.Id, nId) : (nId, s.Id);
                if (seen.Add(key))
                    yield return (s, _byId[nId]);
            }
        }
    }
}
