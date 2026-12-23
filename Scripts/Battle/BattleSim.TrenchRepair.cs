using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Shells wear down trenches that nobody holds as well, and a garrison left in peace shores its own trench up again.
/// A trench that is blown in stays blown in, and concrete cannot be mended during a battle.
/// </summary>
public sealed partial class BattleSim
{
    /// <summary>Foot soldiers, in plate or not. Gun crews, horsemen, tanks and the Golem do not dig.</summary>
    public static bool CanRepairTrench(UnitDefinition def) => def.ModelCount > 1 && !def.Has(UnitTrait.Artillery) && !def.Has(UnitTrait.Cavalry);

    /// <summary>Trained engineers, one kind on each side: the Tempest Sappers and the Iron Hex squads.</summary>
    public static bool IsEngineer(UnitDefinition def) => def.Has(UnitTrait.ArcConduit) || def.Has(UnitTrait.RunicPlate);

    /// <summary>A shell's effect on trenches without a garrison, by the same reach and strength as on held ones. Call it before the shell hurts anybody.</summary>
    internal void ShellEmptyTrenches(Vec2 impact, ArtilleryBatterySpec shell)
    {
        for (int i = 0; i < Trenches.Count; i++)
        {
            var t = Trenches[i];
            if (t.IsDestroyed || t.IsPillbox) continue; // walls are hit where they stand, held or not
            float d = t.Center.DistanceTo(impact);
            if (d >= shell.ExplosionRadius * 0.7f || GarrisonOf(t) is not null) continue;
            if (t.IsHasty && shell.Damage >= 40f && d < shell.ExplosionRadius * 0.25f) DestroyTrench(t.Id);
            else DamageTrench(t.Id, shell.CanDestroyTrench ? Rules.HeavyShellTrenchDamage : Rules.LightShellTrenchDamage);
        }
    }

    /// <summary>The living squad inside a trench; one still on its way does not count.</summary>
    private SquadState? GarrisonOf(TrenchSegment t) =>
        t.OccupantSquadId is { } id && GetSquad(id) is { IsAlive: true, IsInTrench: true } s && s.GarrisonTrenchId == t.Id ? s : null;

    private void UpdateTrenchRepair(float dt)
    {
        for (int i = 0; i < Squads.Count; i++)
        {
            var s = Squads[i];
            bool disturbed = s.FireFlashTimer > 0f || s.Suppression > Rules.RepairMaxSuppression;
            s.QuietSeconds = disturbed ? 0f : s.QuietSeconds + dt;
            s.IsRepairing = false;
            s.TrenchCondition = 1f;
        }
        for (int i = 0; i < Trenches.Count; i++)
        {
            var t = Trenches[i];
            if (t.IsDestroyed || t.IsPillbox || t.Integrity >= 1f || GarrisonOf(t) is not { } s) continue;
            s.TrenchCondition = t.Integrity;
            if (!s.IsCombatEffective || s.QuietSeconds < Rules.RepairQuietSeconds || !CanRepairTrench(s.Def)) continue;
            float hands = (float)s.AliveModels / s.Def.ModelCount * (IsEngineer(s.Def) ? Rules.EngineerRepairMult : 1f);
            t.Integrity = MathF.Min(1f, t.Integrity + Rules.TrenchRepairPerSecond * hands * dt);
            s.TrenchCondition = t.Integrity;
            s.IsRepairing = t.Integrity < 1f;
        }
    }
}
