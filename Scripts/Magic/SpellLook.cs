using Godot;

namespace OverTheVeil.Magic;

/// <summary>How a spell shows itself: its mark on the ground (pattern in spell_ground.gdshader), its light and how long it lingers.</summary>
/// <param name="Linger">Seconds the marks stay after the spell itself has ended.</param>
/// <param name="LightHeight">Metres above the ground; the light is the spell's own, not a general tint.</param>
public sealed record SpellLook(int Pattern, Color Dark, Color Glow, float Energy, Color Light, float LightEnergy, float LightHeight, float Linger)
{
    public static readonly Color Gold = new(1.0f, 0.80f, 0.45f), Lightning = new(0.62f, 0.78f, 1.0f), GreenFire = new(0.16f, 0.62f, 0.05f),
        HotIron = new(1.0f, 0.15f, 0.02f);

    public static SpellLook Of(string spellId) => spellId switch
    {
        "fr_aegis_sigil" => new(0, new(0.16f, 0.12f, 0.07f), Gold, 2.4f, Gold, 2.4f, 4f, 1.5f),
        "fr_solar_flare" => new(1, new(0.018f, 0.015f, 0.012f), new(1.0f, 0.30f, 0.05f), 2.6f, new(1.0f, 0.82f, 0.55f), 22f, 6.5f, 2.5f),
        "gb_spectral_mist" => new(2, new(0.42f, 0.47f, 0.50f), Colors.Black, 0f, new(0.62f, 0.78f, 0.85f), 0.5f, 3f, 2.5f),
        "gb_arc_tempest" => new(3, new(0.014f, 0.014f, 0.017f), Lightning, 4.5f, Lightning, 0.8f, 8f, 4.5f),
        "de_viridian_barrage" => new(4, new(0.022f, 0.028f, 0.012f), GreenFire, 2.6f, GreenFire, 3.5f, 2.5f, 2.5f),
        "de_iron_hex_surge" => new(5, new(0.025f, 0.016f, 0.012f), HotIron, 3.2f, HotIron, 3.2f, 2f, 1.5f),
        "ah_raise_muddead" => new(6, new(0.028f, 0.021f, 0.014f), new(0.72f, 0.74f, 0.42f), 0.6f, new(0.70f, 0.74f, 0.45f), 0.7f, 1.5f, 4.5f),
        _ => new(7, new(0.006f, 0.005f, 0.008f), new(0.55f, 0.10f, 0.12f), 1.3f, new(0.6f, 0.12f, 0.12f), 0.5f, 7f, 1.5f),
    };
}
