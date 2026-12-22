using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.Magic;

/// <summary>What drifts, burns or flies over each spell's ground.</summary>
internal static class SpellPuffs
{
    private static readonly Color Earth = new(0.075f, 0.056f, 0.040f, 0.95f), Storm = new(0.045f, 0.048f, 0.058f, 0.75f),
        Mist = new(0.30f, 0.35f, 0.38f, 0.30f), Gas = new(0.17f, 0.22f, 0.05f, 0.34f), Shadow = new(0.010f, 0.008f, 0.011f, 0.80f),
        Grave = new(0.25f, 0.26f, 0.19f, 0.26f), Steam = new(0.17f, 0.16f, 0.15f, 0.22f);

    /// <summary>Seconds between puffs.</summary>
    public static float Every(string spell) => spell switch
    {
        "gb_spectral_mist" => 0.025f,
        "gb_arc_tempest" => 0.07f,
        "de_viridian_barrage" => 0.016f,
        "ah_raise_muddead" => 0.02f,
        "ah_dread_toll" => 0.03f,
        _ => 0.08f,
    };

    public static void Add(string spell, PuffPool pool, float age, float radius, Vector3 centre, Func<float, Vector3> spot, Vector3[] fires)
    {
        var up = Vector3.Up;
        switch (spell)
        {
            case "fr_aegis_sigil": // motes of light rising off the lines
                pool.Add(spot(0.9f), up * pool.Next(0.5f, 1.2f), pool.Next(1.2f, 2.2f), 0.17f, 0.07f, SpellLook.Gold with { A = 0.8f }, glow: 2.5f, fadeIn: 0.3f);
                break;
            case "fr_solar_flare":
                if (age < 0.35f) pool.Add(centre + up * 9f, pool.Around(5f) + up * pool.Next(-4f, 3f), 0.5f, 2f, 6f, new Color(1f, 0.72f, 0.36f, 0.5f), glow: 3f);
                else pool.Add(spot(0.9f), up * pool.Next(0.6f, 1.6f), pool.Next(1.5f, 2.6f), 0.7f, 2.4f, Steam, fadeIn: 0.4f);
                break;
            case "gb_spectral_mist": // a bank that hugs the ground
                pool.Add(spot(0.95f) + up * pool.Next(0.3f, 1.4f), pool.Around(0.5f) + new Vector3(0.35f, 0.05f, 0f), pool.Next(3f, 5f), 4.5f, pool.Next(8f, 11f), Mist, drag: 0.1f, fadeIn: 0.8f);
                break;
            case "gb_arc_tempest": // the cloud the lightning comes from
                pool.Add(centre + pool.Around(radius * 0.8f) + up * pool.Next(13f, 15.5f), pool.Around(0.8f), pool.Next(1.8f, 3f), 5f, pool.Next(8f, 11f), Storm, fadeIn: 0.35f);
                break;
            case "de_viridian_barrage":
                var fire = fires[(int)pool.Next(0f, fires.Length - 0.01f)];
                pool.Add(fire + pool.Around(0.7f) + up * 0.25f, up * pool.Next(1.6f, 3.6f), pool.Next(0.5f, 1.0f), pool.Next(1.2f, 1.9f), 0.4f, SpellLook.GreenFire with { A = 0.7f }, glow: 0.8f);
                if (pool.Next(0f, 1f) < 0.16f)
                    pool.Add(spot(0.9f) + up * 0.6f, pool.Around(0.5f) + new Vector3(0.3f, 0.25f, 0f), pool.Next(2.2f, 3.8f), 2.8f, pool.Next(5f, 7.5f), Gas, fadeIn: 0.6f);
                break;
            case "de_iron_hex_surge": // sparks and heat off the iron
                pool.Add(spot(0.9f) + up * 0.1f, pool.Around(0.8f) + up * pool.Next(1.5f, 4f), pool.Next(0.6f, 1.3f), 0.20f, 0.08f, SpellLook.HotIron with { A = 1f }, fall: 1.5f, glow: 4f);
                if (pool.Next(0f, 1f) < 0.35f) pool.Add(spot(0.9f), up * pool.Next(0.5f, 1.1f), pool.Next(1.5f, 2.5f), 0.8f, 2.4f, Steam, fadeIn: 0.4f);
                break;
            case "ah_raise_muddead": // the graves break open
                pool.Add(spot(0.9f), pool.Around(1.3f) + up * pool.Next(3f, 7.5f), pool.Next(0.8f, 1.4f), 0.6f, pool.Next(1.3f, 2.4f), Earth, fall: 9.5f);
                if (pool.Next(0f, 1f) < 0.3f) pool.Add(spot(0.9f) + up * 0.3f, new Vector3(0.2f, 0.3f, 0f), pool.Next(2.5f, 4f), 2.4f, pool.Next(5f, 7.5f), Grave, fadeIn: 0.7f);
                break;
            default: // Dread Toll: shadow pours from the bell and runs out along the ground
                pool.Add(centre + pool.Around(1.4f) + up * pool.Next(5f, 7.5f), pool.Around(0.4f) + up * -2.2f, pool.Next(1.4f, 2.4f), 2.2f, 4.5f, Shadow, drag: 0f, fadeIn: 0.2f);
                Vector3 from = spot(0.6f), away = from - centre;
                pool.Add(from + up * 0.8f, new Vector3(away.X, 0f, away.Z).Normalized() * pool.Next(2f, 4.5f) + up * 0.3f, pool.Next(1.2f, 2f), 2.2f, 5f, Shadow, drag: 0.5f, fadeIn: 0.2f);
                break;
        }
    }

    /// <summary>Where lightning hits: a white flash, thrown earth and a wisp of smoke.</summary>
    public static void Strike(PuffPool pool, Vector3 at)
    {
        pool.Add(at + Vector3.Up * 0.4f, Vector3.Zero, 0.14f, 1.2f, 2.2f, SpellLook.Lightning with { A = 0.9f }, glow: 4f);
        for (int i = 0; i < 5; i++)
            pool.Add(at, pool.Around(2.6f) + Vector3.Up * pool.Next(2f, 6f), pool.Next(0.6f, 1.0f), 0.5f, 1.7f, Earth, fall: 9.5f);
        pool.Add(at + Vector3.Up * 0.5f, Vector3.Up * 0.8f, pool.Next(1.5f, 2.5f), 1.4f, 4.2f, Steam, fadeIn: 0.2f);
    }
}
