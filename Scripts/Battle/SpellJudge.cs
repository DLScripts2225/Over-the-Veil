namespace OverTheVeil.Battle;

using OverTheVeil.Core;
using OverTheVeil.Magic;

/// <summary>
/// What a spell would be worth at a spot right now, for the battle AI. Worth is counted in regiments: 1 is about one full
/// regiment destroyed or saved. Pure C#.
/// </summary>
public static class SpellJudge
{
    /// <summary>The AI keeps its Aether when nothing on the field is worth at least this much per 100 Aether.</summary>
    public const float MinWorthPer100Aether = 0.55f;
    /// <summary>With the pool nearly full, saving gains nothing: from here on a small effect will do.</summary>
    public const float FullPool = 85f, MinWorthWhenFull = 0.08f;

    public readonly record struct Choice(SpellDefinition Spell, Vec2 Center, float Worth)
    {
        public float PerAether => Worth / Spell.AetherCost * 100f;
    }

    /// <summary>The best spell that is ready, whether or not it can be paid for yet; null when none is worth casting.</summary>
    public static Choice? Best(BattleSim sim, Alliance side)
    {
        float minWorth = sim.Aether.Get(side) >= FullPool ? MinWorthWhenFull : MinWorthPer100Aether;
        Choice? best = null;
        foreach (var spell in SpellBook.ForAlliance(side))
        {
            if (sim.SpellCooldown(side, spell.Id) > 0f) continue;
            if (BestSpot(sim, side, spell) is not { } c || c.PerAether < minWorth) continue;
            if (best is null || c.PerAether > best.Value.PerAether) best = c;
        }
        return best;
    }

    /// <summary>The squad to centre one spell on, and what the spell would do there.</summary>
    public static Choice? BestSpot(BattleSim sim, Alliance side, SpellDefinition spell)
    {
        bool onFriends = spell.TargetKind == SpellTargetKind.FriendlyArea;
        Span<float> worth = stackalloc float[sim.Squads.Count];
        for (int i = 0; i < sim.Squads.Count; i++)
        {
            var s = sim.Squads[i];
            worth[i] = s.IsCombatEffective && (s.Side == side) == onFriends && (onFriends || !sim.IsHiddenBattery(s)) ? WorthOn(sim, spell.Id, s) : 0f;
        }

        Choice? best = null;
        for (int i = 0; i < sim.Squads.Count; i++)
        {
            if (worth[i] <= 0f) continue;
            var center = sim.Squads[i].Position;
            float total = 0f;
            for (int j = 0; j < sim.Squads.Count; j++)
                if (worth[j] > 0f && sim.Squads[j].Position.DistanceTo(center) <= spell.Radius) total += worth[j];
            if (best is null || total > best.Value.Worth) best = new Choice(spell, center, total);
        }
        return best;
    }

    private static float WorthOn(BattleSim sim, string spellId, SquadState s)
    {
        var rules = sim.Rules;
        switch (spellId)
        {
            case "gb_arc_tempest": return 1.4f * HarmShare(s, rules.ArcTempestDamage * BattleSim.SpellHarmMult(s, rules)); // all at once, so the shock to morale counts too
            case "de_viridian_barrage": return HarmShare(s, (rules.ViridianBurst + rules.ViridianDps * 6f) * BattleSim.SpellHarmMult(s, rules)) + (s.Def.Armor >= 40 ? 0.05f : 0f);
            case "ah_dread_toll":
                if (s.Def.IsUnbreakable) return 0f;
                // Breaking a shaken squad is worth far more than frightening a fresh one.
                float drained = (rules.DreadTollBurst + rules.DreadTollDrain * 4f) * (s.Def.Has(UnitTrait.FierceResolve) ? 0.65f : 1f);
                return s.Morale <= drained ? 0.45f * Health(s) : 0.35f * drained / 100f * (1.4f - s.Morale / 100f);
            case "fr_solar_flare":
                return s.BlindedTimer > 0f ? 0f : 0.11f * Health(s) * (Threats(sim, s) > 0 ? 1f : 0.2f) * (1f - s.Suppression / 200f);
            case "fr_aegis_sigil": return s.AegisTimer > 0f ? 0f : 0.10f * Danger(sim, s);
            case "de_iron_hex_surge": return s.HexSurgeTimer > 0f ? 0f : 0.065f * Danger(sim, s);
            // Mist hides men from rifles, not from bayonets, and it is wasted on men already in a trench.
            case "gb_spectral_mist": return s.IsConcealed ? 0f : 0.10f * Danger(sim, s, beyond: 10f) * (s.IsInTrench ? 0.4f : 1f);
            case "ah_raise_muddead":
                return Math.Min(BattleSim.RaisedModels(s.Def, rules), s.StartingModels - s.AliveModels) / (float)s.Def.ModelCount;
            default: return 0f;
        }
    }

    /// <summary>Share of a full regiment that this much damage would destroy.</summary>
    private static float HarmShare(SquadState s, float damage) => Math.Min(damage, s.TotalHp) / s.Def.TotalHp;

    private static float Health(SquadState s) => (float)s.AliveModels / s.Def.ModelCount;

    /// <summary>How hard a squad is pressed: enemies that can hurt it now, and fire already pinning it.</summary>
    private static float Danger(BattleSim sim, SquadState s, float beyond = 0f) =>
        Math.Min(2.5f, Threats(sim, s, beyond) * 0.7f + s.Suppression / 60f) * (Threats(sim, s, beyond) > 0 ? 1f : 0f);

    private static int Threats(BattleSim sim, SquadState s, float beyond = 0f)
    {
        int n = 0;
        foreach (var e in sim.Squads)
        {
            if (e.Side == s.Side || !e.IsCombatEffective || e.Def.Has(UnitTrait.Artillery)) continue;
            float d = e.Position.DistanceTo(s.Position);
            if (d > beyond && d <= MathF.Max(e.Def.Range, 5f)) n++;
        }
        return n;
    }
}
