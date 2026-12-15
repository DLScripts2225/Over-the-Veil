namespace OverTheVeil.Audio;

/// <summary>Canonical sound IDs and asset path conventions for Assets/Audio/&lt;id&gt;.{ogg,wav}.</summary>
public static class SoundIds
{
    public const string UiClick = "ui_click";
    public const string RifleVolley = "rifle_volley";
    public const string MgBurst = "mg_burst";
    public const string ArtilleryFire = "artillery_fire";
    public const string ArtilleryImpact = "artillery_impact";
    public const string AmbientWarRoom = "ambient_warroom";
    public const string AmbientTrench = "ambient_trench";

    public const string SpellAegis = "spell_aegis";
    public const string SpellFlare = "spell_flare";
    public const string SpellMist = "spell_mist";
    public const string SpellArc = "spell_arc";
    public const string SpellViridian = "spell_viridian";
    public const string SpellHex = "spell_hex";
    public const string SpellRaise = "spell_raise";
    public const string SpellDread = "spell_dread";

    public static readonly IReadOnlyList<string> All = new[]
    {
        UiClick, RifleVolley, MgBurst, ArtilleryFire, ArtilleryImpact,
        AmbientWarRoom, AmbientTrench,
        SpellAegis, SpellFlare, SpellMist, SpellArc,
        SpellViridian, SpellHex, SpellRaise, SpellDread,
    };

    public static string ForSpell(string spellId) => spellId switch
    {
        "fr_aegis_sigil" => SpellAegis,
        "fr_solar_flare" => SpellFlare,
        "gb_spectral_mist" => SpellMist,
        "gb_arc_tempest" => SpellArc,
        "de_viridian_barrage" => SpellViridian,
        "de_iron_hex_surge" => SpellHex,
        "ah_raise_muddead" => SpellRaise,
        "ah_dread_toll" => SpellDread,
        _ => SpellAegis,
    };

    public static string RelativeOggPath(string id) => $"Assets/Audio/{id}.ogg";
    public static string RelativeWavPath(string id) => $"Assets/Audio/{id}.wav";
}

/// <summary>Pure-C# volume & mute state with linear-to-dB conversion.</summary>
public sealed class AudioMixerState
{
    private float _master = 0.85f;
    private float _sfx = 0.90f;
    private float _ambient = 0.55f;

    public float MasterVolume
    {
        get => _master;
        set => _master = Math.Clamp(value, 0f, 1f);
    }

    public float SfxVolume
    {
        get => _sfx;
        set => _sfx = Math.Clamp(value, 0f, 1f);
    }

    public float AmbientVolume
    {
        get => _ambient;
        set => _ambient = Math.Clamp(value, 0f, 1f);
    }

    public bool Muted { get; set; }

    public float EffectiveSfxLinear => Muted ? 0f : _master * _sfx;
    public float EffectiveAmbientLinear => Muted ? 0f : _master * _ambient;

    public static float LinearToDb(float linear) =>
        linear <= 0.0001f ? -80f : 20f * MathF.Log10(linear);
}
