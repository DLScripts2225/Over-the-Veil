using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Plays the first moments of a battle on a throwaway copy while the real one loads. The AI's first orders and spells run a lot
/// of code for the first time, which would otherwise freeze the opening. Run it before the real <see cref="BattleSim"/> is made:
/// both use the ground in <see cref="TerrainField"/>, and the last one made sets it. Pure C#.
/// </summary>
public static class BattleRehearsal
{
    private const float Seconds = 2.5f, BetweenOrders = 0.5f;

    public static void Run(BattleSetup setup)
    {
        float untilOrders = 0f;
        var sim = new BattleSim(setup with { OnCompleted = null })
        {
            AiOverride = (s, dt) =>
            {
                untilOrders -= dt;
                if (untilOrders > 0f) return;
                untilOrders = BetweenOrders;
                BattleAi.Update(s, Alliance.Entente);
                BattleAi.Update(s, Alliance.CentralPowers);
            },
        };
        while (sim.ElapsedTime < Seconds && !sim.IsFinished) sim.StepFixed(BattleClock.FixedTick);
    }
}
