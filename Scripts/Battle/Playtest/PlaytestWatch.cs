namespace OverTheVeil.Battle.Playtest;

using OverTheVeil.Core;

/// <summary>
/// Hand-off for watching a playtest in the real battle scene: PlaytestScreen stores the config,
/// BattleScreen calls <see cref="Attach"/> on its new sim so both sides are AI-commanded. Pure C#.
/// </summary>
public static class PlaytestWatch
{
    public static PlaytestConfig? Pending { get; set; }

    public static BattleSetup CreateSetup(PlaytestConfig cfg)
    {
        var a = ArmyPresets.Parse(cfg.ArmyA);
        var b = ArmyPresets.Parse(cfg.ArmyB);
        bool attackerIsA = cfg.Attacker != PlaytestAttacker.B;
        var (atk, def) = attackerIsA ? (a, b) : (b, a);
        if (cfg.MatchPower is { } ratio)
            (atk, def) = ArmyPresets.MatchPower(atk, def, ratio, cfg.WarYear);
        int battleSeed = cfg.MapMode == PlaytestMapMode.Varied ? cfg.Seed * 1000 + 1 : 0;
        var atkAlliance = attackerIsA ? Alliance.Entente : Alliance.CentralPowers;
        var defAlliance = attackerIsA ? Alliance.CentralPowers : Alliance.Entente;
        return new("playtest", $"Playtest: {cfg.ArmyA} vs {cfg.ArmyB}", atkAlliance, defAlliance,
            atk, def, null,
            TerrainType: cfg.Terrain,
            AttackerMunitions: cfg.Munitions,
            DefenderMunitions: cfg.Munitions,
            DefenderFortLevel: cfg.FortLevel,
            Rules: cfg.Rules,
            BattleSeed: battleSeed,
            WarYear: cfg.WarYear);
    }

    public static void Attach(BattleSim sim)
    {
        var cfg = Pending;
        if (cfg is null) return;
        Pending = null; // one battle only; later battles in the session use the normal AI
        var a = new PlaytestCommander(Alliance.Entente, cfg.StrategyA, cfg.SpellsA);
        var b = new PlaytestCommander(Alliance.CentralPowers, cfg.StrategyB, cfg.SpellsB);
        sim.AiOverride = (s, dt) => { a.Update(s, dt); b.Update(s, dt); };
    }
}
