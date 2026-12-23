using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Two men wheeling an ammunition cart up to the guns.</summary>
public partial class SupplyCartView : Node3D
{
    private const float MetresPerCycle = 1.47f; // of the walk clip
    private static ArrayMesh? _cart; // the same for every cart: building one takes long enough to stall a frame
    private readonly MultiMesh? _men;
    private Vector3 _last;
    private bool _placed;
    private float _walked;

    public SupplyCartView() : this(Alliance.Entente) { }

    public SupplyCartView(Alliance side)
    {
        _men = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = CrewMesh(side), InstanceCount = 2 };
        for (int i = 0; i < 2; i++) _men.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3(i == 0 ? -0.42f : 0.42f, 0f, -0.62f)));
        AddChild(new MultiMeshInstance3D { Multimesh = _men, Layers = 2 });
        AddChild(new MeshInstance3D { Mesh = _cart ??= BuildCart(), Layers = 2 });
    }

    /// <summary>Makes the models while the battle loads, so that the first cart does not hold up the fighting.</summary>
    public static void Preload()
    {
        _cart ??= BuildCart();
        CrewMesh(Alliance.Entente);
        CrewMesh(Alliance.CentralPowers);
    }

    private static Mesh CrewMesh(Alliance side)
    {
        var def = UnitRoster.Get(side == Alliance.Entente ? "fr_poilu" : "de_infanterie");
        return SkinnedSoldiers.CrewMeshFor(def, 0) ?? UnitMeshBuilder.GetMesh(def);
    }

    private static ArrayMesh BuildCart()
    {
        var b = new MeshPartBuilder();
        var wood = UnitMaterials.Plain(new Color(0.23f, 0.16f, 0.09f), 0.88f);
        var iron = UnitMaterials.RustIron();
        b.AddBox(wood, new Vector3(0.80f, 0.06f, 1.10f), new Vector3(0f, 0.42f, 0.35f));
        b.AddBox(wood, new Vector3(0.62f, 0.30f, 0.42f), new Vector3(0f, 0.60f, 0.58f));
        b.AddBox(wood, new Vector3(0.58f, 0.26f, 0.38f), new Vector3(0.03f, 0.58f, 0.12f), new Vector3(0f, 0.12f, 0f));
        foreach (float x in new[] { -0.46f, 0.46f })
        {
            b.AddCylinder(wood, 0.34f, 0.34f, 0.06f, new Vector3(x, 0.34f, 0.35f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), 16);
            b.AddCylinder(iron, 0.07f, 0.07f, 0.10f, new Vector3(x, 0.34f, 0.35f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), 10);
            b.AddBox(wood, new Vector3(0.05f, 0.05f, 0.75f), new Vector3(x * 0.75f, 0.70f, -0.35f), new Vector3(0.45f, 0f, 0f));
        }
        return b.Commit();
    }

    public void MoveTo(Vector3 at, float yaw)
    {
        float moved = _placed ? new Vector2(at.X - _last.X, at.Z - _last.Z).Length() : 0f;
        _last = at;
        _placed = true;
        Position = at;
        Rotation = new Vector3(0f, yaw, 0f);
        _walked += moved / MetresPerCycle;
        float step = moved > 1e-4f ? MetresPerCycle * 0.5f : 0f;
        for (int i = 0; i < 2; i++) _men?.SetInstanceCustomData(i, new Color(Mathf.PosMod(_walked + i * 0.4f, 1f) * Mathf.Tau, step, 0f, 0f));
    }
}
