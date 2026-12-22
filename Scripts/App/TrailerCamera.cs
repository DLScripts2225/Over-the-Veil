using Godot;
using OverTheVeil.Battle;

namespace OverTheVeil.App;

/// <summary>
/// Free film camera for trailer battles: lower and closer than the player's camera, with a longer lens and a slight handheld sway.
/// It only changes the viewpoint; lighting, models and effects stay as in the game.
/// </summary>
public sealed partial class TrailerCamera : Camera3D
{
    private const float MinGroundClearance = 0.7f;
    private float _time;
    private Vector3? _subject;

    public static TrailerCamera Attach(BattleScreen battle)
    {
        var cam = new TrailerCamera { Name = "TrailerCamera", Far = 380f };
        battle.AddChild(cam);
        cam.MakeCurrent();
        return cam;
    }

    /// <summary>Starts a new shot: the next frame jumps to its subject instead of easing towards it.</summary>
    public void Cut() => _subject = null;

    /// <summary>
    /// Looks at a moving subject. Yaw 0 stands on its +Z side, as in <see cref="RtsCamera"/>. Heights are above the ground.
    /// </summary>
    public void Follow(Vector2 subject, float lookHeight, float distance, float height, float yawDeg, float fov, float sway = 0.03f)
    {
        var target = Ground(subject.X, subject.Y, lookHeight);
        _subject = _subject is { } last ? last.Lerp(target, 0.12f) : target;
        var look = _subject.Value;

        float yaw = Mathf.DegToRad(yawDeg);
        var pos = new Vector3(look.X + distance * Mathf.Sin(yaw), 0f, look.Z + distance * Mathf.Cos(yaw));
        pos.Y = Math.Max(look.Y - lookHeight + height, TerrainTextures.SampleHeight(pos.X, pos.Z) + MinGroundClearance);

        _time += 1f / 30f;
        pos += new Vector3(Mathf.Sin(_time * 1.7f), Mathf.Sin(_time * 2.3f + 1f), 0f) * sway;
        look += new Vector3(Mathf.Sin(_time * 1.1f + 2f), Mathf.Sin(_time * 1.9f), 0f) * sway;
        Fov = fov;
        Position = pos;
        LookAt(look, Vector3.Up);
    }

    public static Vector3 Ground(float x, float z, float height) => new(x, TerrainTextures.SampleHeight(x, z) + height, z);
}
