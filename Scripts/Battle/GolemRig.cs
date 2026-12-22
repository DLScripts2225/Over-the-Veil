using System;
using Godot;

namespace OverTheVeil.Battle;

/// <summary>Joint angles for one frame of the golem's walk, radians. Positive swing = limb forward; bends fold back.</summary>
public readonly record struct GolemPose(
    float HipL, float HipR, float KneeL, float KneeR,
    float ShoulderL, float ShoulderR, float ElbowL, float ElbowR)
{
    /// <summary>Standing at rest, arms hanging with a slight bend.</summary>
    public static readonly GolemPose Rest = new(0f, 0f, 0.06f, 0.06f, 0f, 0f, 0.12f, 0.12f);
}

/// <summary>
/// Draws the Prague Golem's legs and arms as separate pieces hinged at hip, knee, shoulder and elbow, riding
/// on the body transform the regiment's MultiMesh draws (which holds only the body; see <see cref="BodyMesh"/>).
/// </summary>
public partial class GolemRig : Node3D
{
    private static Mesh? _body;
    private static readonly Mesh?[] _parts = new Mesh?[8];
    private static readonly string[] Names = { "thigh", "shin", "upperarm", "forearm" };
    private readonly MeshInstance3D[] _pieces = new MeshInstance3D[8]; // thigh, shin, upper arm, forearm ×(L, R)

    /// <summary>Pelvis, torso, head and core without limbs.</summary>
    public static Mesh BodyMesh => _body ??= MachineModels.Piece("golem", "body") ?? Commit(PragueGolemBuilder.BuildBody);

    public override void _Ready()
    {
        for (int i = 0; i < 8; i++)
        {
            float sx = i < 4 ? -1f : 1f;
            _parts[i] ??= MachineModels.Piece("golem", $"{Names[i % 4]}_{(i < 4 ? "l" : "r")}") ?? (i % 4) switch
            {
                0 => Commit(b => PragueGolemBuilder.BuildThigh(b, sx)),
                1 => Commit(b => PragueGolemBuilder.BuildShin(b, sx)),
                2 => Commit(b => PragueGolemBuilder.BuildUpperArm(b, sx)),
                _ => Commit(b => PragueGolemBuilder.BuildForearm(b, sx)),
            };
            _pieces[i] = new MeshInstance3D { Mesh = _parts[i], TopLevel = true, Layers = 2 };
            AddChild(_pieces[i]);
        }
    }

    /// <summary>Places every limb for a body drawn at <paramref name="body"/>.</summary>
    public void Sync(Transform3D body, in GolemPose p)
    {
        if (_pieces[0] is null) return;
        Visible = true;
        Leg(0, -1f, body, p.HipL, p.KneeL);
        Leg(4, 1f, body, p.HipR, p.KneeR);
        Arm(2, -1f, body, p.ShoulderL, p.ElbowL);
        Arm(6, 1f, body, p.ShoulderR, p.ElbowR);
    }

    private void Leg(int i, float sx, Transform3D body, float swing, float bend)
    {
        var thigh = body * Hinge(PragueGolemBuilder.Hip(sx), -swing);
        _pieces[i].GlobalTransform = thigh;
        _pieces[i + 1].GlobalTransform = thigh * Hinge(PragueGolemBuilder.Knee(sx), bend);
    }

    private void Arm(int i, float sx, Transform3D body, float swing, float bend)
    {
        // Arms hang slightly out from the barrel chest, more so as they swing.
        var upper = body * Hinge(PragueGolemBuilder.Shoulder(sx), -swing, sx * 0.05f);
        _pieces[i].GlobalTransform = upper;
        _pieces[i + 1].GlobalTransform = upper * Hinge(PragueGolemBuilder.Elbow(sx), -bend);
    }

    /// <summary>Rotation about the X axis (then Z) through <paramref name="pivot"/>.</summary>
    private static Transform3D Hinge(Vector3 pivot, float pitch, float roll = 0f) =>
        new Transform3D(Basis.Identity, pivot) * new Transform3D(Basis.FromEuler(new Vector3(pitch, 0f, roll)), Vector3.Zero)
        * new Transform3D(Basis.Identity, -pivot);

    private static ArrayMesh Commit(Action<MeshPartBuilder> build)
    {
        var b = new MeshPartBuilder();
        build(b);
        return b.Commit();
    }
}
