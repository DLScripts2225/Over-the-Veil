namespace OverTheVeil.Campaign;

/// <summary>
/// A second army close to the battle joins an attack. The first regiments up to <see cref="Army.MaxRegiments"/> go in at once,
/// the rest follow as reserves. Only attackers get this: defenders have their trenches and the city's garrison.
/// </summary>
public static class AttackSupport
{
    /// <summary>Both armies together bring at most this many regiments.</summary>
    public const int MaxRegiments = 12;

    /// <summary>How far from the battle a second army may stand.</summary>
    public const float Radius = 7f;

    /// <summary>The army that could join this attack: rested enough to march there, and the one that adds most.</summary>
    public static Army? For(Army attacker, SectorPoint battle, IEnumerable<Army> armies, int warYear) =>
        attacker.Regiments.Count >= MaxRegiments ? null
            : armies.Where(a => a != attacker && a.Id != attacker.Id && a.Owner == attacker.Owner && a.CanMove && !a.IsDefeated
                    && a.WorldPos.DistanceTo(battle) <= MathF.Min(Radius, a.FreeMp))
                .MaxBy(a => Contribution(attacker, a, warYear).Sum(r => r.StrengthIn(warYear)));

    /// <summary>The regiments the second army sends: its best, as many as there is room for.</summary>
    public static IReadOnlyList<Regiment> Contribution(Army attacker, Army support, int warYear) =>
        support.Regiments.Where(r => !r.IsDestroyed).OrderByDescending(r => r.StrengthIn(warYear))
            .Take(Math.Max(0, MaxRegiments - attacker.Regiments.Count)).ToList();

    /// <summary>
    /// Both as one army for a single battle. It holds the same regiments, so losses reach their owners; call
    /// <see cref="Settle"/> afterwards. Returns the attacker itself when nobody joins.
    /// </summary>
    public static Army Join(Army attacker, Army? support, int warYear)
    {
        if (support is null) return attacker;
        var force = new Army(attacker.Id, $"{attacker.Name} + {support.Name}", attacker.Owner, attacker.PrimaryNation, attacker.SectorId)
        {
            Faction = attacker.Faction,
            WorldPos = attacker.WorldPos,
            CarriedMunitions = attacker.CarriedMunitions,
            FreeMp = attacker.FreeMp,
            MaxFreeMp = attacker.MaxFreeMp,
        };
        force.RestoreState(attacker.Fatigue, false, null);
        force.Regiments.AddRange(attacker.Regiments);
        force.Regiments.AddRange(Contribution(attacker, support, warYear));
        return force;
    }

    /// <summary>Hands the result back to both armies. The second one has used its march and goes back to where it stood.</summary>
    public static void Settle(Army force, Army attacker, Army? support, SectorPoint battle)
    {
        if (support is null) return;
        attacker.Regiments.RemoveAll(r => r.IsDestroyed);
        support.Regiments.RemoveAll(r => r.IsDestroyed);
        attacker.CarriedMunitions = force.CarriedMunitions;
        support.SpendMovement(MathF.Max(1f, support.WorldPos.DistanceTo(battle)));
    }
}
