namespace OverTheVeil.Battle;

using OverTheVeil.Core;

// Counter-battery: a battery stays hidden until its own firing, or enemies close by, give it away. Its pit protects it while it stands.
public sealed partial class BattleSim
{
    private sealed class BatteryExposure
    {
        public float Salvos;
        public float Seconds; // since the first salvo the enemy still remembers
        public float QuietSeconds;
        public Vec2 GunPos;
    }

    private readonly Dictionary<string, BatteryExposure> _exposure = new();

    /// <summary>Called for every salvo or barrage ordered: flash and smoke tell the enemy a little more about where the guns are.</summary>
    internal void ExposeBattery(SquadState battery)
    {
        if (!_exposure.TryGetValue(battery.Id, out var e) || HasMoved(battery, e))
            _exposure[battery.Id] = e = new BatteryExposure { GunPos = battery.Position };
        e.Salvos = Math.Min(Rules.BatterySpottedSalvos, e.Salvos + 1f);
        e.QuietSeconds = 0f;
    }

    /// <summary>
    /// Whether the other side knows where this battery stands: it has fired enough salvos from here and they had time to range on it, or enemies are close enough to see it.
    /// The battle AI may only pick out batteries for which this is true.
    /// </summary>
    public bool IsBatterySpotted(SquadState battery)
    {
        if (Rules.BatterySpottedSalvos <= 0) return true;
        if (_exposure.TryGetValue(battery.Id, out var e) && !HasMoved(battery, e) && e.Salvos >= Rules.BatterySpottedSalvos && e.Seconds >= Rules.BatteryRangingSeconds) return true;
        foreach (var s in Squads)
            if (s.Side != battery.Side && s.IsCombatEffective && s.Position.DistanceTo(battery.Position) <= Rules.BatterySightRange) return true;
        return false;
    }

    /// <summary>An enemy battery the AI does not know about yet, so must not aim at.</summary>
    public bool IsHiddenBattery(SquadState squad) => squad.Def.Has(UnitTrait.Artillery) && !IsBatterySpotted(squad);

    private static bool HasMoved(SquadState battery, BatteryExposure e) =>
        e.GunPos.DistanceTo(battery.Position) > ArtilleryDispersion.BatteryMoveTolerance;

    /// <summary>Guns that fall silent are lost sight of again, one salvo at a time; moving them loses the enemy at once.</summary>
    private void UpdateBatteryExposure(float dt)
    {
        if (_exposure.Count == 0) return;
        foreach (var sq in Squads)
        {
            if (!_exposure.TryGetValue(sq.Id, out var e)) continue;
            if (HasMoved(sq, e)) { _exposure.Remove(sq.Id); continue; }
            e.Seconds += dt;
            e.QuietSeconds += dt;
            if (e.QuietSeconds <= Rules.BatteryQuietSeconds) continue;
            e.Salvos -= dt / Rules.BatteryForgetSeconds;
            if (e.Salvos <= 0f) _exposure.Remove(sq.Id);
        }
    }

    /// <summary>Share of a harmful spell that still reaches a squad: a gun pit helps, trenches do not.</summary>
    public static float SpellHarmMult(SquadState target, BattleRulesConfig rules) => target.IsInGunPit ? rules.GunPitDamageMult : 1f;
}
