using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// When the attacking AI throws a squad's smoke: on a manned trench in throwing range, just before going in, once fire has
/// begun to keep its men down. One screen per trench at a time. Pure C#.
/// </summary>
public static class AiSquadSmoke
{
    private const float WorthIt = 25f; // suppression of the trench
    private const float TooClose = 6f;

    public static bool TryScreenAssault(BattleSim sim, SquadState squad)
    {
        if (!BattleSim.IsReadyToThrowSmoke(squad)) return false;
        SquadState? trench = null;
        float nearest = sim.Rules.SquadSmokeRange;
        foreach (var e in sim.Squads)
        {
            if (e.Side == squad.Side || !e.IsCombatEffective || !e.IsInTrench || !e.Def.HasRanged) continue;
            float away = e.Position.DistanceTo(squad.Position);
            if (away < nearest) (trench, nearest) = (e, away);
        }
        if (trench is null || nearest < TooClose) return false;
        if (trench.Suppression < WorthIt) return false;
        if (sim.Artillery.IsObscuredBySmoke(squad.Position, trench.Position)) return false;
        foreach (var friend in sim.Squads) // someone else's canister may still be in the air
            if (friend.Side == squad.Side && friend.SmokeCooldown > sim.Rules.SquadSmokeCooldown - 3f
                && friend.Position.DistanceTo(squad.Position) < 12f) return false;
        return sim.OrderThrowSmoke(squad.Id, trench.Position);
    }
}
