namespace OverTheVeil.Campaign;

// The second army in an attack (AttackSupport): who joins the battle that is waiting, and the player's say in it.
public sealed partial class CampaignSim
{
    private Army PendingAttacker => ArmyById(PendingClash!.AttackerArmyId)!;

    /// <summary>The army that joins the waiting attack, or null.</summary>
    public Army? PendingSupport() => PendingClash?.SupportArmyId is { } id ? ArmyById(id) : null;

    /// <summary>The army that could join the waiting attack, whether or not it has been called.</summary>
    public Army? PossibleSupport() =>
        PendingClash is null ? null : PendingSupport() ?? AttackSupport.For(PendingAttacker, PendingAttacker.WorldPos, Armies, WarYear);

    /// <summary>Calls the second army to the player's attack, or leaves it out.</summary>
    public void SetPendingSupport(bool joins)
    {
        if (!CanCancelPendingClash) return;
        PendingClash = PendingClash! with { SupportArmyId = joins ? PossibleSupport()?.Id : null };
    }

    /// <summary>Everyone who attacks in the battle that is waiting.</summary>
    public Army PendingAttackers() => AttackSupport.Join(PendingAttacker, PendingSupport(), WarYear);

    /// <summary>Hands losses back. Returns the army that now leads: the second one, if only that is left.</summary>
    private Army SettleSupport(Army force, Army attacker, Army? support)
    {
        if (support is null) return attacker;
        AttackSupport.Settle(force, attacker, support, attacker.WorldPos);
        if (support.IsDefeated) Armies.Remove(support);
        else if (attacker.IsDefeated)
        {
            Armies.Remove(attacker);
            return support;
        }
        return attacker;
    }
}
