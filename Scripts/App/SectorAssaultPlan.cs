using OverTheVeil.Battle;
using OverTheVeil.Battle.Playtest;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Attacker plan for the trailer's conquest battle: shell two front sectors, lay smoke, then storm and hold both. Pure C#.</summary>
public sealed class SectorAssaultPlan
{
    private readonly Alliance _side;
    private readonly int _first, _second;
    private readonly float _bombardSeconds;
    private readonly bool _concentrate;
    private float _untilDecision;
    private bool _smokeLaid;

    public SectorAssaultPlan(Alliance side, int first, int second, float bombardSeconds, bool concentrate)
    {
        (_side, _first, _second, _bombardSeconds, _concentrate) = (side, first, second, bombardSeconds, concentrate);
    }

    /// <summary>Both sides: this plan attacks while the shipping battle AI defends.</summary>
    public Action<BattleSim, float> AgainstDoctrine()
    {
        var defender = new PlaytestCommander(NationInfo.Opponent(_side), PlaytestStrategy.Doctrine);
        return (sim, dt) => { Update(sim, dt); defender.Update(sim, dt); };
    }

    public void Update(BattleSim sim, float dt)
    {
        if ((_untilDecision -= dt) > 0f) return;
        _untilDecision = 0.5f;

        var fronts = sim.Objectives.Where(o => o.Kind == ObjectiveKind.FrontSector).ToList();
        var a = fronts[_first];
        var b = fronts[_second];
        var mine = sim.Squads.Where(s => s.Side == _side && s.IsCombatEffective).ToList();
        bool firstTaken = a.Controller == _side;

        foreach (var gun in mine.Where(s => s.Def.Has(UnitTrait.Artillery)))
        {
            var aim = firstTaken ? b.Position : a.Position;
            if (!mine.Any(s => s.Position.DistanceTo(aim) < 16f))
                sim.Artillery.TryOrderFire(sim, gun.Id, ArtilleryFireMode.PointBombardment, aim, aim);
        }
        BattleAi.CastBestSpell(sim, _side);
        if (sim.ElapsedTime >= _bombardSeconds && sim.Reserves.FirstOrDefault(r => r.Side == _side && !r.Deployed) is { } next)
            sim.TryDeployReserve(_side, next.Id); // the second army follows as fast as it can
        if (sim.ElapsedTime < _bombardSeconds) return;

        var assault = mine.Where(s => !s.Def.Has(UnitTrait.Artillery)).OrderBy(s => s.SpecIndex).ToList();
        if (!_smokeLaid)
        {
            _smokeLaid = true;
            foreach (var s in assault)
                sim.TryOrderSquadMortar(s.Id, SquadMortarKind.Smoke, s.Position + (a.Position - s.Position) * 0.55f);
        }
        var atkFacing = _side == Alliance.Entente ? new Vec2(0f, 1f) : new Vec2(0f, -1f);
        for (int i = 0; i < assault.Count; i++)
        {
            bool toFirst = _concentrate ? !firstTaken || i == assault.Count - 1 : i % 2 == 0;
            var obj = toFirst ? a : b;
            var s = assault[i];
            var spot = sim.SlotPlanner.ReserveSpot(
                s.Id, obj.Position, atkFacing, s.FootprintHalfWidth, s.FootprintHalfDepth, sim, $"plan_{obj.Id}");
            if (s.Position.DistanceTo(spot) > 1.8f && (s.Order == OrderKind.Hold || s.TargetPos.DistanceTo(spot) > 1.2f))
                sim.IssueAssault(s.Id, spot, keepSlotReservation: true);
        }
    }
}
