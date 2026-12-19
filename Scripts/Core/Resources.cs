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

    public ResourceBundle ClampNonNegative() => new(
        Math.Max(0, Treasury),
        Math.Max(0, Food),
        Math.Max(0, CoalSteel),
        Math.Max(0, Munitions),
        Math.Max(0, Manpower),
        Math.Max(0, Aether));
}
