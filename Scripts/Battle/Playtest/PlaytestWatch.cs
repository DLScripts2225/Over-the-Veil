namespace OverTheVeil.Battle.Playtest;

using OverTheVeil.Core;

/// <summary>
/// Hand-off for watching a playtest in the real battle scene: PlaytestScreen stores the config,
/// BattleScreen calls <see cref="Attach"/> on its new sim so both sides are AI-commanded. Pure C#.
/// </summary>
public static class PlaytestWatch
{
    public static PlaytestConfig? Pending { get; set; }

    public static BattleSetup CreateSetup(PlaytestConfig cfg) =>
        new("playtest", $"Playtest: {cfg.ArmyA} vs {cfg.ArmyB}", Alliance.Entente, Alliance.CentralPowers,
            ArmyPresets.Parse(cfg.ArmyA), ArmyPresets.Parse(cfg.ArmyB), null);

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
