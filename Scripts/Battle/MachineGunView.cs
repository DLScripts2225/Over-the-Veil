using Godot;

namespace OverTheVeil.Battle;

/// <summary>Tripod machine guns of one squad: carried on the march, set down in front of the gunner when he halts.</summary>
public partial class MachineGunView : Node3D
{
    /// <summary>Low behind the gun, between kneeling and lying (see <see cref="SkinnedSoldiers.LivingPose"/>).</summary>
    public const float GunnerPosture = 1.45f;
    private const float Reach = 0.78f, ParapetHeight = 0.86f;
    private readonly MultiMesh _guns;
    private readonly float[] _down; // 0 carried, 1 set up

    public MachineGunView() : this(1) { }

    public MachineGunView(int count)
    {
        _down = new float[count];
        Array.Fill(_down, 1f);
        _guns = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = MachineModels.Piece("vickers", "body"), InstanceCount = count };
        AddChild(new MultiMeshInstance3D { Multimesh = _guns, Layers = 2 });
    }

    public void Follow(int gun, Vector3 man, float yaw, bool still, bool onParapet, float recoil, float dt)
    {
        _down[gun] = Mathf.MoveToward(_down[gun], still ? 1f : 0f, dt * 1.8f);
        float down = Mathf.SmoothStep(0f, 1f, _down[gun]);
        var turn = Basis.FromEuler(new Vector3(0f, yaw, 0f));
        var spot = man + turn * new Vector3(0f, 0f, Reach);
        spot.Y = onParapet ? man.Y + ParapetHeight : TerrainTextures.SampleHeight(spot.X, spot.Z);
        spot += turn * new Vector3(0f, 0f, -0.012f * recoil);
        var set = new Transform3D(turn, spot);
        var carried = new Transform3D(turn * Basis.FromEuler(new Vector3(0.35f, 0f, 0.25f)), man + turn * new Vector3(-0.16f, 0.72f, 0.22f));
        _guns.SetInstanceTransform(gun, carried.InterpolateWith(set, down));
    }
}
