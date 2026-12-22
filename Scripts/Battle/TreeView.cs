using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Draws the simulation's trees as a stump and a trunk each (baked by Tools/AssetPipeline/soldiers/tree.py), batched per wood,
/// and topples a trunk away from the blast when its tree is felled.
/// </summary>
public partial class TreeView : Node3D
{
    private const float BreakHeight = 0.9f; // where every model snaps, as in tree.py
    private static readonly float[] TrunkLength = { 2.6f, 3.7f, 4.8f, 5.7f };
    private static readonly string[] Names = { "a", "b", "c", "d" };

    private readonly record struct Trunk(MultiMesh Mesh, int Slot, Transform3D Home);

    private sealed class Fall
    {
        public required Trunk Trunk;
        public required Transform3D Rest;
        public required Vector3 Landing;
        public required float Life;
        public float Age;
    }

    private readonly Dictionary<BattleTree, Trunk> _trunks = new();
    private readonly List<Fall> _falls = new();
    private readonly Random _rng = new(1918);

    /// <summary>Throws up dirt where a trunk snaps and where it lands.</summary>
    public Action<Vector3>? Burst { get; set; }

    public void Build(IReadOnlyList<BattleTree> trees, BattlefieldLayout layout)
    {
        foreach (var group in trees.GroupBy(t => (t.Wood, t.Variant)))
        {
            var some = group.ToArray();
            var wood = layout.WoodClusters[group.Key.Wood];
            var bounds = new Aabb(new Vector3(wood.X, TerrainField.SampleHeight(wood.X, wood.Z), wood.Z), Vector3.Zero).Grow(wood.Radius + 9f);
            var stumps = AddBatch(Names[group.Key.Variant] + "_stump", some.Length, bounds);
            var trunks = AddBatch(Names[group.Key.Variant] + "_trunk", some.Length, bounds);
            for (int i = 0; i < some.Length; i++)
            {
                var tree = some[i];
                var foot = new Vector3(tree.Position.X, TerrainField.SampleHeight(tree.Position.X, tree.Position.Z) - 0.08f, tree.Position.Z);
                var basis = Basis.FromEuler(new Vector3(Next(-0.08f, 0.08f), tree.Yaw, Next(-0.08f, 0.08f))) * Basis.FromScale(new Vector3(tree.Width, tree.Height, tree.Width));
                var home = new Transform3D(basis, foot + basis.Y * BreakHeight);
                float shade = Next(0.75f, 1.15f);
                stumps.SetInstanceTransform(i, new Transform3D(basis, foot));
                trunks.SetInstanceTransform(i, home);
                stumps.SetInstanceColor(i, new Color(shade, shade, shade));
                trunks.SetInstanceColor(i, new Color(shade, shade, shade));
                _trunks[tree] = new Trunk(trunks, i, home);
                if (tree.IsFelled) trunks.SetInstanceTransform(i, RestOf(tree, home, out _));
            }
        }
        LayOldLogs(layout);
    }

    public void OnFelled(BattleTree tree)
    {
        if (!_trunks.TryGetValue(tree, out var trunk)) return;
        var rest = RestOf(tree, trunk.Home, out var landing);
        _falls.Add(new Fall { Trunk = trunk, Rest = rest, Landing = landing, Life = 0.9f + 0.18f * TrunkLength[tree.Variant] * tree.Height });
        Burst?.Invoke(trunk.Home.Origin);
    }

    public void Sync(float dt)
    {
        if (dt <= 0f) return;
        for (int k = _falls.Count - 1; k >= 0; k--)
        {
            var fall = _falls[k];
            float before = fall.Age;
            fall.Age += dt;
            float landed = fall.Life * 0.85f;
            // Slow at first, then faster and faster; one small bounce when it hits the ground.
            float t = fall.Age < landed ? MathF.Pow(fall.Age / landed, 2.6f) : 1f - 0.035f * MathF.Sin(Math.Min(1f, (fall.Age - landed) / (fall.Life - landed)) * MathF.PI);
            var turn = Quaternion.Identity.Slerp(TurnBetween(fall.Trunk.Home, fall.Rest), t);
            var at = fall.Trunk.Home.Origin.Lerp(fall.Rest.Origin, t);
            bool done = fall.Age >= fall.Life;
            fall.Trunk.Mesh.SetInstanceTransform(fall.Trunk.Slot, done ? fall.Rest : new Transform3D(new Basis(turn) * fall.Trunk.Home.Basis, at));
            if (before < landed && fall.Age >= landed) Burst?.Invoke(fall.Landing);
            if (done) _falls.RemoveAt(k);
        }
    }

    private static Quaternion TurnBetween(Transform3D from, Transform3D to) => new(from.Basis.Y.Normalized(), to.Basis.Y.Normalized());

    /// <summary>Most trunks stay hinged on their stump with the crown on the ground; the rest are blown clean off.</summary>
    private static Transform3D RestOf(BattleTree tree, Transform3D home, out Vector3 landing)
    {
        var fall = new Vector3(tree.FallDirection.X, 0f, tree.FallDirection.Z);
        bool blownOff = MathF.Sin(tree.Yaw * 7f) > 0.3f; // fixed per tree
        var butt = home.Origin;
        if (blownOff)
        {
            butt += fall * 0.7f;
            butt.Y = TerrainField.SampleHeight(butt.X, butt.Z) + 0.16f * tree.Width;
        }
        landing = butt + fall * (TrunkLength[tree.Variant] * tree.Height);
        landing.Y = TerrainField.SampleHeight(landing.X, landing.Z) + 0.12f;
        var turn = new Quaternion(home.Basis.Y.Normalized(), (landing - butt).Normalized());
        return new Transform3D(new Basis(turn) * home.Basis, butt);
    }

    /// <summary>Trunks felled long before this battle.</summary>
    private void LayOldLogs(BattlefieldLayout layout)
    {
        foreach (var wood in layout.WoodClusters)
        {
            var logs = AddBatch(Names[1] + "_trunk", wood.LogCount, new Aabb(new Vector3(wood.X, TerrainField.SampleHeight(wood.X, wood.Z), wood.Z), Vector3.Zero).Grow(wood.Radius + 6f));
            int used = 0;
            for (int l = 0; l < wood.LogCount; l++)
            {
                float angle = Next(0f, MathF.Tau), reach = MathF.Sqrt(Next(0f, 1f)) * wood.Radius * 0.9f;
                float x = wood.X + MathF.Cos(angle) * reach, z = wood.Z + MathF.Sin(angle) * reach;
                if (BattleTrees.NearTrench(x, z, 4.5f) || BattleTrees.InCrater(x, z)) continue;
                float yaw = Next(0f, MathF.Tau), size = Next(0.65f, 0.95f);
                var from = new Vector3(x, TerrainField.SampleHeight(x, z) + 0.10f, z);
                var to = from + new Vector3(MathF.Cos(yaw), 0f, MathF.Sin(yaw)) * TrunkLength[1] * size;
                to.Y = TerrainField.SampleHeight(to.X, to.Z) + 0.08f;
                var turn = new Quaternion(Vector3.Up, (to - from).Normalized());
                logs.SetInstanceTransform(used, new Transform3D(new Basis(turn) * Basis.FromEuler(new Vector3(0f, Next(0f, MathF.Tau), 0f)) * Basis.FromScale(Vector3.One * size), from));
                logs.SetInstanceColor(used++, new Color(0.7f, 0.7f, 0.7f));
            }
            logs.VisibleInstanceCount = used;
        }
    }

    private MultiMesh AddBatch(string piece, int count, Aabb bounds)
    {
        var mesh = MachineModels.Piece("tree", piece) ?? throw new InvalidOperationException($"The tree piece '{piece}' was never imported.");
        var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = count, CustomAabb = bounds };
        AddChild(new MultiMeshInstance3D { Multimesh = batch, Name = piece });
        return batch;
    }

    private float Next(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}
