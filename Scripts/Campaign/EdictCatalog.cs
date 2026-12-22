namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

/// <summary>What an edict gives and costs each turn. The rules and every text on screen read these same numbers.</summary>
public sealed record EdictSpec(string Name, ResourceBundle PerTurn, int PublicOrder)
{
    public string Describe()
    {
        var parts = PerTurn.Parts().Select(p => $"{p.Amount:+0;-0} {p.Name}").ToList();
        if (PublicOrder != 0) parts.Add($"{PublicOrder:+0;-0} Public Order");
        return parts.Count == 0 ? $"{Name}: no effect." : $"{Name}: {string.Join(", ", parts)} a turn.";
    }
}

public static class EdictCatalog
{
    private static readonly IReadOnlyDictionary<ProvincialEdict, EdictSpec> All = new Dictionary<ProvincialEdict, EdictSpec>
    {
        [ProvincialEdict.None] = new("No Edict", ResourceBundle.Zero, 0),
        [ProvincialEdict.WarBonds] = new("War Bonds", new(45, 0, 0, 0, 0, 0), -2),
        [ProvincialEdict.TotalMobilization] = new("Total Mobilization", new(-30, 0, 0, 15, 35, 0), -3),
        [ProvincialEdict.RationingAndHarvest] = new("Rationing & Harvest", new(-25, 30, 0, 0, 0, 0), 4),
        [ProvincialEdict.VeilSanction] = new("Veil Sanction", new(0, 0, 0, 0, 0, 8), -3),
    };

    public static EdictSpec Get(ProvincialEdict edict) => All[edict];
}
