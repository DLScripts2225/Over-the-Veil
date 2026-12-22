namespace OverTheVeil.Core;

/// <summary>Multi-resource bundle for the 1914 campaign economy + Over the Veil Aether.</summary>
public readonly record struct ResourceBundle(
    int Treasury,
    int Food,
    int CoalSteel,
    int Munitions,
    int Manpower,
    int Aether)
{
    public static readonly ResourceBundle Zero = new(0, 0, 0, 0, 0, 0);

    public static ResourceBundle operator +(ResourceBundle a, ResourceBundle b) => new(
        a.Treasury + b.Treasury,
        a.Food + b.Food,
        a.CoalSteel + b.CoalSteel,
        a.Munitions + b.Munitions,
        a.Manpower + b.Manpower,
        a.Aether + b.Aether);

    public static ResourceBundle operator -(ResourceBundle a, ResourceBundle b) => new(
        a.Treasury - b.Treasury,
        a.Food - b.Food,
        a.CoalSteel - b.CoalSteel,
        a.Munitions - b.Munitions,
        a.Manpower - b.Manpower,
        a.Aether - b.Aether);

    public bool CanAfford(ResourceBundle cost) =>
        Treasury >= cost.Treasury &&
        Food >= cost.Food &&
        CoalSteel >= cost.CoalSteel &&
        Munitions >= cost.Munitions &&
        Manpower >= cost.Manpower &&
        Aether >= cost.Aether;

    /// <summary>Everything in the bundle that is not zero, by the name the player knows it by.</summary>
    public IEnumerable<(string Name, int Amount)> Parts() => new[]
    {
        ("Treasury", Treasury), ("Food", Food), ("Coal & Steel", CoalSteel), ("Munitions", Munitions), ("Manpower", Manpower), ("Aether", Aether),
    }.Where(p => p.Item2 != 0);

    /// <summary>What is missing to pay a price, or null if it can be paid.</summary>
    public string? Shortfall(ResourceBundle cost)
    {
        var missing = (cost - this).Parts().Where(p => p.Amount > 0).Select(p => $"{p.Amount} {p.Name}").ToList();
        return missing.Count == 0 ? null : $"You are {string.Join(" and ", missing)} short.";
    }

    /// <summary>A price in words.</summary>
    public string InWords() => string.Join(", ", Parts().Select(p => $"{p.Amount} {p.Name}"));

    public ResourceBundle ClampNonNegative() => new(
        Math.Max(0, Treasury),
        Math.Max(0, Food),
        Math.Max(0, CoalSteel),
        Math.Max(0, Munitions),
        Math.Max(0, Manpower),
        Math.Max(0, Aether));
}
