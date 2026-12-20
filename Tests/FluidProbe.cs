using OverTheVeil.Battle;
using OverTheVeil.Core;

namespace OverTheVeil.Tests;

/// <summary>One soldier as drawn on a given frame, plus the place he is meant to be in.</summary>
public readonly record struct ManPose(bool Alive, float X, float Z, float Heading, float PlaceX, float PlaceZ, int Slot);

/// <summary>
/// Runs a battle and its soldiers exactly the way the battle screen does, at a chosen frame rate and
/// without Godot, so movement can be measured from what the player would see.
/// </summary>
public sealed class FluidProbe
{
    public BattleSim Sim { get; }
    private readonly BattleClock _clock = new();
    private readonly float _frame;
    private readonly SoldierMotion _motion = new();
    private readonly Dictionary<string, SquadSoldiers> _men = new();

    public FluidProbe(BattleSim sim, int fps)
    {
        Sim = sim;
        _frame = 1f / fps;
        foreach (var s in sim.Squads)
        {
            _men[s.Id] = new SquadSoldiers(sim, s, TerrainField.SampleHeight);
            _motion.Add(_men[s.Id]);
        }
    }

    public void Frame()
    {
        int ticks = _clock.Advance(_frame, 1f, out _);
        for (int i = 0; i < ticks; i++)
        {
            Sim.StepFixed(BattleClock.FixedTick);
            _motion.Tick(Sim);
        }
    }

    public void Run(float seconds, Action? eachFrame = null)
    {
        int frames = (int)MathF.Round(seconds / _frame);
        for (int i = 0; i < frames; i++) { Frame(); eachFrame?.Invoke(); }
    }

    public bool InColumn(SquadState s) => _men[s.Id].InColumn;

    public ManPose[] Men(SquadState s)
    {
        var loco = _men[s.Id].Locomotion;
        var poses = new ManPose[loco.Capacity];
        for (int i = 0; i < poses.Length; i++)
        {
            ref readonly var m = ref loco.Soldiers[i];
            var (px, pz) = m.Alive ? loco.PlaceOf(i) : (m.WorldX, m.WorldZ);
            var drawn = _men[s.Id].PoseOf(i, _clock.Alpha);
            poses[i] = new ManPose(m.Alive, drawn.X, drawn.Z, drawn.Heading, px, pz, m.AssignedSlot);
        }
        return poses;
    }
}
