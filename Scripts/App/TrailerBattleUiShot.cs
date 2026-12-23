using Godot;
using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.App;

/// <summary>Films the battle screen with a full army: paused at the start, a squad chosen, and in the middle of the fight.</summary>
public static class TrailerBattleUiShot
{
    public static async Task RunAsync(GameStateNode game)
    {
        var setup = TrailerShotRunner.EntenteAttack with
        {
            AttackerRegiments = TrailerShotRunner.Specs("fr_poilu", "gb_tommy", "fr_templars", "gb_markiv", "fr_chasseurs", "fr_cuirassiers", "gb_vickers", "fr_canon75"),
        };
        var battle = await TrailerShotRunner.LoadBattleAsync(game, setup);
        var sim = battle.GetSim();
        await TrailerShotRunner.Film(game, "paused", 40, _ => { });
        battle.SelectSquads(sim.Squads.Where(s => s.Side == Alliance.Entente).Take(1).Select(s => s.Id));
        await TrailerShotRunner.Film(game, "selected", 40, _ => { });
        battle.StartCoach();
        await TrailerShotRunner.Film(game, "guide_move", 40, _ => { });
        var men = sim.Squads.First(s => s.Side == Alliance.Entente);
        sim.IssueMove(men.Id, men.Position + new Vec2(0f, 2f));
        await TrailerShotRunner.Film(game, "guide_cover", 10, _ => { });
        sim.IssueGarrison(men.Id, sim.Trenches.First(t => t.Side == Alliance.Entente && !t.IsPillbox && t.OccupantSquadId is null).Id);
        sim.TryCastSpell(Alliance.Entente, "fr_solar_flare", new Vec2(0f, 15f));
        await TrailerShotRunner.Film(game, "guide_sector", 40, _ => { });
        sim.SetSpeed(2f);
        foreach (var squad in sim.Squads.Where(s => s.Side == Alliance.Entente && !s.Def.Has(UnitTrait.Artillery))) sim.IssueAssault(squad.Id, new Vec2(squad.Position.X, 10f));
        await TrailerShotRunner.Film(game, "fight", 900, _ => { });
    }
}
