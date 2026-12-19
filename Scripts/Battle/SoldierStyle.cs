using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

public enum HelmetKind { Adrian, Brodie, Stahlhelm, Pickelhaube, Kepi, Fez, Beret, GasHood }
public enum RifleKind { None, Lebel, Gewehr98, Enfield, Mannlicher }
public enum PackKind { Azor, Tornister, Webbing, Austro }
public enum ArmorKind { None, TemplarCuirass, Sappenpanzer }

/// <summary>Per-unit uniform, kit and weapon description consumed by <see cref="SoldierMeshBuilder"/>.</summary>
public sealed record SoldierStyle
{
    public Nation Nation { get; init; }
    public Color Coat { get; init; }
    public Color Trousers { get; init; }
    public Color Puttees { get; init; }
    public bool Greatcoat { get; init; }          // knee-length capote vs hip-length tunic
    public bool Jackboots { get; init; }
    public HelmetKind Helmet { get; init; }
    public Color HelmetPaint { get; init; }
    public RifleKind Rifle { get; init; }
    public PackKind Pack { get; init; }
    public ArmorKind Armor { get; init; }
    public Color Rune { get; init; } = Colors.White;
    public bool GasMask { get; init; }
    public bool StickGrenades { get; init; }
    public bool Moustache { get; init; }
    public bool AetherCoil { get; init; }
    public bool GlowEyes { get; init; }
    public float MudHeight { get; init; } = 0.7f;
    public Color Skin { get; init; } = new(0.78f, 0.60f, 0.48f);
    public Color Webbing { get; init; } = new(0.30f, 0.20f, 0.12f);

    public static SoldierStyle For(UnitDefinition def)
    {
        var dye = UnitMaterials.UniformDye(def.Nation);
        var rune = Rgb(NationInfo.AccentColor(def.Nation));
        var s = def.Nation switch
        {
            Nation.France => new SoldierStyle
            {
                Nation = def.Nation, Coat = dye, Trousers = dye.Darkened(0.06f), Puttees = dye.Darkened(0.12f),
                Greatcoat = true, Helmet = HelmetKind.Adrian, HelmetPaint = new Color(0.40f, 0.47f, 0.54f),
                Rifle = RifleKind.Lebel, Pack = PackKind.Azor, Moustache = true, Rune = rune,
            },
            Nation.Britain => new SoldierStyle
            {
                Nation = def.Nation, Coat = dye, Trousers = dye, Puttees = dye.Darkened(0.08f),
                Helmet = HelmetKind.Brodie, HelmetPaint = new Color(0.33f, 0.33f, 0.24f),
                Rifle = RifleKind.Enfield, Pack = PackKind.Webbing, Webbing = new Color(0.55f, 0.50f, 0.36f), Rune = rune,
            },
            Nation.Germany => new SoldierStyle
            {
                Nation = def.Nation, Coat = dye, Trousers = new Color(0.40f, 0.40f, 0.37f), Puttees = dye,
                Jackboots = true, Helmet = HelmetKind.Stahlhelm, HelmetPaint = new Color(0.30f, 0.32f, 0.28f),
                Rifle = RifleKind.Gewehr98, Pack = PackKind.Tornister, Rune = rune,
            },
            _ => new SoldierStyle
            {
                Nation = def.Nation, Coat = dye, Trousers = dye.Darkened(0.05f), Puttees = dye.Darkened(0.1f),
                Helmet = HelmetKind.Kepi, HelmetPaint = dye.Darkened(0.1f),
                Rifle = RifleKind.Mannlicher, Pack = PackKind.Austro, Rune = rune,
            },
        };

        return def.VisualTag switch
        {
            "fr_beret" => s with { Coat = new Color(0.17f, 0.19f, 0.27f), Trousers = new Color(0.17f, 0.19f, 0.27f), Greatcoat = false, Helmet = HelmetKind.Beret, HelmetPaint = new Color(0.12f, 0.13f, 0.2f) },
            "fr_templar" => s with { Armor = ArmorKind.TemplarCuirass, HelmetPaint = new Color(0.60f, 0.62f, 0.66f), Rune = new Color(0.72f, 0.56f, 1.0f), Pack = PackKind.Webbing, Webbing = new Color(0.28f, 0.19f, 0.12f) },
            "fr_cuirassier" => s with { Armor = ArmorKind.TemplarCuirass, Greatcoat = false, Jackboots = true },
            "fr_fieldgun" => s with { Rifle = RifleKind.None, Pack = PackKind.Webbing },
            "gb_mistwalker" => s with { Helmet = HelmetKind.GasHood, GlowEyes = true, MudHeight = 0.9f },
            "gb_sapper" => s with { AetherCoil = true },
            "de_infantry" => s with { Helmet = HelmetKind.Pickelhaube, HelmetPaint = new Color(0.07f, 0.06f, 0.05f) },
            "de_sturm" => s with { StickGrenades = true, Pack = PackKind.Webbing, Webbing = new Color(0.26f, 0.18f, 0.12f), MudHeight = 0.85f },
            "de_mortar" => s with { Rifle = RifleKind.None, Pack = PackKind.Webbing },
            "de_ironhex" => s with { Armor = ArmorKind.Sappenpanzer, Pack = PackKind.Webbing, HelmetPaint = new Color(0.27f, 0.29f, 0.25f) },
            "de_alchemist" => s with { GasMask = true, GlowEyes = true },
            "ah_fez" => s with { Helmet = HelmetKind.Fez, HelmetPaint = new Color(0.55f, 0.10f, 0.11f) },
            "ah_siegemortar" => s with { Rifle = RifleKind.None },
            "ah_revenant" => s with { MudHeight = 1.35f, Skin = new Color(0.28f, 0.30f, 0.28f), GlowEyes = true, Coat = new Color(0.14f, 0.14f, 0.13f), Trousers = new Color(0.12f, 0.11f, 0.10f), HelmetPaint = new Color(0.16f, 0.17f, 0.16f), Rune = new Color(0.64f, 0.46f, 1.0f) },
            _ => s,
        };
    }

    private static Color Rgb((float R, float G, float B) c) => new(c.R, c.G, c.B);
}
