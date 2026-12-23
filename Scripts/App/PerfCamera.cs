using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.App;

/// <summary>
/// Moves the player's own camera round the four ways a battle is usually watched, twenty seconds each, following the fighting.
/// The order depends on battle time alone, so two captures of the same battle can be compared.
/// </summary>
public sealed class PerfCamera(BattleScreen battle)
{
    public static readonly (string Name, float Distance, float Pitch, float Yaw)[] Shots =
        { ("player", 46f, 44f, 180f), ("wide", 70f, 36f, 200f), ("close", 15f, 22f, 150f), ("mid", 28f, 30f, 215f) };

    private const float ShotSeconds = 20f, MoveSeconds = 3f;
    private Vector2 _focus;

    public int Shot { get; private set; }

    public void Update(float dt)
    {
        var sim = battle.GetSim();
        float time = sim.ElapsedTime;
        int turn = (int)(time / ShotSeconds);
        Shot = turn % Shots.Length;
        float moved = turn == 0 ? 1f : Mathf.SmoothStep(0f, 1f, Math.Min(1f, time % ShotSeconds / MoveSeconds));
        Look(Follow(sim, dt), Shots[(turn + Shots.Length - 1) % Shots.Length], Shots[Shot], moved);
    }

    public void Hold(int shot) => Look(Follow(battle.GetSim(), 10f), Shots[shot], Shots[shot], 1f);

    private Vector2 Follow(BattleSim sim, float dt)
    {
        var sum = Vector2.Zero;
        int firing = 0;
        foreach (var squad in sim.Squads)
        {
            if (!squad.IsAlive || squad.FireFlashTimer <= 0f) continue;
            sum += new Vector2(squad.Position.X, squad.Position.Z);
            firing++;
        }
        if (firing > 0) _focus = _focus.Lerp(sum / firing, 1f - MathF.Exp(-0.6f * dt));
        return _focus;
    }

    private void Look(Vector2 at, (string, float Distance, float Pitch, float Yaw) from, (string, float Distance, float Pitch, float Yaw) to, float t)
    {
        var focus = new Vector3(at.X, TerrainTextures.SampleHeight(at.X, at.Y) + 1f, at.Y);
        battle.GetRtsCamera().SetView(focus, Mathf.Lerp(from.Distance, to.Distance, t), Mathf.Lerp(from.Pitch, to.Pitch, t), Mathf.Lerp(from.Yaw, to.Yaw, t));
    }
}
