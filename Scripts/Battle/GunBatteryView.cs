using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// A battery: each gun is a carriage and a barrel that recoils along its bore, served by motion-captured men who
/// load after every shot. A gun that is knocked out stays where it stood with its crew around it.
/// </summary>
public partial class GunBatteryView : Node3D
{
    /// <summary>Place and task of one crewman: metres from the gun, the way he faces, how low he works, and whether he loads.</summary>
    private readonly record struct Post(float X, float Z, float Yaw, float Posture, bool Loads = false);

    private sealed record Piece(string Model, float Elevation, float Recoil, Vector3 Muzzle, Post[] Posts);

    private static readonly Piece Canon75 = new("canon75", 9f, 0.62f, new Vector3(0f, 1.32f, 1.95f), new Post[]
    {
        new(-0.52f, -0.95f, 0.15f, 1f), new(0.62f, -1.20f, -0.35f, 0f, Loads: true), new(1.35f, -1.75f, -0.9f, 1f), new(-1.15f, -2.05f, 0.35f, 0f),
    });

    private static readonly Piece Minenwerfer = new("minenwerfer", 58f, 0.16f, new Vector3(0f, 1.08f, 0.32f), new Post[]
    {
        new(-0.80f, -0.35f, 0.9f, 1f), new(0.95f, -0.85f, -0.75f, 0f, Loads: true), new(0.15f, -1.45f, 0f, -1f),
    });

    private static readonly Piece Skoda = new("skoda", 55f, 0.42f, new Vector3(0f, 2.80f, 1.20f), new Post[]
    {
        new(-1.20f, -0.55f, 1.0f, 0f), new(1.25f, -1.15f, -0.9f, 0f, Loads: true), new(0.45f, -2.05f, -0.1f, 0f), new(-0.95f, -1.90f, 0.5f, 1f),
    });

    private const float LoadDelay = 0.9f, LoadTime = 2.4f;
    private readonly Piece _piece;
    private readonly MultiMesh _bodies, _barrels;
    private readonly MultiMesh?[] _men = new MultiMesh?[SkinnedSoldiers.Faces];
    private readonly (int Face, int Index)[] _manAt;
    private readonly float[] _sinceShot, _lastRecoil, _fallen, _stride;
    private readonly bool[] _hidden;

    /// <summary>Where shots leave the barrel, seen from the gun.</summary>
    public Vector3 Muzzle => _piece.Muzzle;

    /// <summary>A battery for this unit, or null if its models are missing.</summary>
    public static GunBatteryView? For(UnitDefinition def)
    {
        var piece = def.VisualTag switch { "fr_fieldgun" => Canon75, "de_mortar" => Minenwerfer, "ah_siegemortar" => Skoda, _ => null };
        return piece is null || MachineModels.Piece(piece.Model, "body") is null || !SkinnedSoldiers.Has(def) ? null : new GunBatteryView(def, piece);
    }

    public GunBatteryView() : this(UnitRoster.Get("fr_canon75"), Canon75) { }

    private GunBatteryView(UnitDefinition def, Piece piece)
    {
        _piece = piece;
        int guns = def.ModelCount;
        _bodies = Batch(MachineModels.Piece(piece.Model, "body")!, guns, false);
        _barrels = Batch(MachineModels.Piece(piece.Model, "barrel")!, guns, false);
        _manAt = new (int, int)[guns * piece.Posts.Length];
        var perFace = new int[SkinnedSoldiers.Faces];
        for (int m = 0; m < _manAt.Length; m++) _manAt[m] = (m % perFace.Length, perFace[m % perFace.Length]++);
        for (int f = 0; f < perFace.Length; f++)
            if (perFace[f] > 0) _men[f] = Batch(SkinnedSoldiers.CrewMeshFor(def, f)!, perFace[f], true);
        _sinceShot = new float[guns];
        Array.Fill(_sinceShot, 99f);
        _lastRecoil = new float[guns];
        _fallen = new float[guns];
        _stride = new float[guns];
        _hidden = new bool[guns];
    }

    private MultiMesh Batch(Mesh mesh, int count, bool men)
    {
        var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = men, Mesh = mesh, InstanceCount = count };
        AddChild(new MultiMeshInstance3D { Multimesh = batch, Layers = 2 });
        return batch;
    }

    public void Serve(int gun, Vector3 at, float yaw, float speed, float recoil, float dt)
    {
        _hidden[gun] = false;
        _fallen[gun] = 0f;
        _sinceShot[gun] = recoil > _lastRecoil[gun] + 0.05f ? 0f : _sinceShot[gun] + dt;
        _lastRecoil[gun] = recoil;
        bool moving = speed > 0.15f;
        if (moving) _stride[gun] = Mathf.PosMod(_stride[gun] + speed * dt / 1.3f, 1f);

        var facing = Basis.FromEuler(new Vector3(0f, yaw, 0f));
        float front = Height(at + facing * new Vector3(0f, 0f, 0.7f)), back = Height(at + facing * new Vector3(0f, 0f, -0.9f));
        var ground = facing * Basis.FromEuler(new Vector3(Math.Clamp(MathF.Atan2(back - front, 1.6f), -0.3f, 0.3f), 0f, 0f));
        PlaceGun(gun, new Transform3D(ground, at with { Y = (front + back) * 0.5f }), Kick(_sinceShot[gun]));

        float load = (_sinceShot[gun] - LoadDelay) / LoadTime;
        for (int p = 0; p < _piece.Posts.Length; p++)
        {
            var post = _piece.Posts[p];
            var spot = at + facing * new Vector3(post.X, 0f, post.Z);
            spot.Y = Height(spot);
            float phase = (_stride[gun] + p * 0.29f) % 1f * Mathf.Tau;
            var pose = moving ? new Color(phase, Math.Clamp(speed * 0.5f, 0.35f, 0.74f), 0f, 0f)
                : post.Loads && load is > 0f and < 1f ? new Color(0f, 0f, 0f, SkinnedSoldiers.StabFrom + load * SkinnedSoldiers.StabSpan)
                : new Color(0f, 0f, post.Posture, 0f);
            PlaceMan(gun, p, new Transform3D(Basis.FromEuler(new Vector3(0f, yaw + (moving ? 0f : post.Yaw), 0f)), spot), pose);
        }
    }

    /// <summary>Knocked out: the carriage sags onto a broken side and its men go down around it.</summary>
    public void Wreck(int gun, Vector3 at, float yaw, float dt)
    {
        if (_fallen[gun] >= 1f && !_hidden[gun]) return;
        _hidden[gun] = false;
        _fallen[gun] = Math.Min(1f, _fallen[gun] + dt * 0.42f);
        float sag = Mathf.SmoothStep(0f, 0.35f, _fallen[gun]);
        float lean = _piece == Canon75 ? 0.34f : 0.12f;
        var facing = Basis.FromEuler(new Vector3(0f, yaw, 0f));
        PlaceGun(gun, new Transform3D(facing * Basis.FromEuler(new Vector3(0.10f * sag, 0f, (gun % 2 == 0 ? lean : -lean) * sag)), at + Vector3.Down * 0.14f * sag), 0.4f * sag);
        for (int p = 0; p < _piece.Posts.Length; p++)
        {
            var post = _piece.Posts[p];
            var spot = at + facing * new Vector3(post.X * 1.25f, 0f, post.Z);
            spot.Y = Height(spot);
            PlaceMan(gun, p, SkinnedSoldiers.FallenTransform(spot, yaw + post.Yaw, 1f, _fallen[gun]), SkinnedSoldiers.DeathPose(gun * 5 + p, _fallen[gun], 0f));
        }
    }

    public void Hide(int gun)
    {
        if (_hidden[gun]) return;
        _hidden[gun] = true;
        var nowhere = new Transform3D(Basis.FromScale(Vector3.Zero), Vector3.Zero);
        _bodies.SetInstanceTransform(gun, nowhere);
        _barrels.SetInstanceTransform(gun, nowhere);
        for (int p = 0; p < _piece.Posts.Length; p++) PlaceMan(gun, p, nowhere, default);
    }

    /// <summary>The barrel jumps back at once and is pushed home again by its springs.</summary>
    private static float Kick(float seconds) =>
        seconds < 0.07f ? seconds / 0.07f : 1f - Mathf.SmoothStep(0.07f, 0.95f, seconds);

    private static float Height(Vector3 at) => TerrainTextures.SampleHeight(at.X, at.Z);

    private void PlaceGun(int gun, Transform3D at, float kick)
    {
        float up = Mathf.DegToRad(_piece.Elevation);
        _bodies.SetInstanceTransform(gun, at);
        _barrels.SetInstanceTransform(gun, at * new Transform3D(Basis.Identity, new Vector3(0f, -MathF.Sin(up), -MathF.Cos(up)) * _piece.Recoil * kick));
    }

    private void PlaceMan(int gun, int post, Transform3D at, Color pose)
    {
        var (face, index) = _manAt[gun * _piece.Posts.Length + post];
        _men[face]!.SetInstanceTransform(index, at);
        _men[face]!.SetInstanceCustomData(index, pose);
    }
}
