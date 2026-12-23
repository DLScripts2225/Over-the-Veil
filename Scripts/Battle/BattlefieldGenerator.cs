using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Assembles the Verdun battlefield: overcast atmosphere, adaptive heightmap with craters and zigzag
/// trenches, modular trench dressing, MultiMesh debris scatter, smoke/ember particles and diegetic
/// objective markers. Each concern lives in its own builder.
/// </summary>
public partial class BattlefieldGenerator : Node3D
{
    private ObjectiveMarkers _objectives = null!;
    private TrenchWreckage _trenches = null!;
    private TreeView _trees = null!;
    private WireView _wire = null!;
    private StructureView _structures = null!;
    private DynamicCraterPool _craters = null!;
    private Node3D _hastyTrenchesRoot = null!;
    private readonly Dictionary<string, TrenchWreckage> _hastyNodes = new();

    public void Build(BattleSim sim)
    {
        TerrainField.ClearDynamicCraters();
        BattleAtmosphere.Build(this);
        AddChild(TerrainMeshBuilder.Build());
        _trenches = new TrenchWreckage { Name = "Trenches" };
        AddChild(_trenches);
        _trenches.Build(TrenchBuilder.Build(this), sim.Trenches.Where(t => !t.IsHasty && !t.IsPillbox));
        _trees = new TreeView { Name = "Trees" };
        AddChild(_trees);
        _trees.Build(sim.Trees, sim.Layout);
        _wire = new WireView { Name = "Wire" };
        AddChild(_wire);
        _wire.Build(sim.Wire, sim.Layout);
        _structures = new StructureView { Name = "Structures" };
        AddChild(_structures);
        _structures.Build(sim.Structures);
        ScatterBuilder.Build(this, sim.Objectives);
        BattleParticles.Build(this);

        _hastyTrenchesRoot = new Node3D { Name = "HastyTrenches" };
        _hastyNodes.Clear();
        AddChild(_hastyTrenchesRoot);

        _craters = new DynamicCraterPool { Name = "DynamicCraters" };
        AddChild(_craters);

        _objectives = new ObjectiveMarkers { Name = "Objectives" };
        AddChild(_objectives);
        _objectives.Build(sim.Objectives);
    }

    public void SpawnHastyTrench(TrenchSegment tr)
    {
        if (_hastyNodes.ContainsKey(tr.Id)) return;
        var node = new TrenchWreckage { Name = $"Hasty_{tr.Id}", Burst = DirtBurst };
        _hastyTrenchesRoot.AddChild(node);
        node.Build(TrenchBuilder.HastyTrench(node, tr), new[] { tr });
        _hastyNodes[tr.Id] = node;
    }

    /// <summary>Throws up dirt: along a trench as it is blown in, and where trees fall.</summary>
    public Action<Vector3>? DirtBurst { get; set; }
    public Action<Vector3, float>? DustCloud { get; set; }

    public void FellTree(BattleTree tree) => _trees.OnFelled(tree);

    public void TearWire(WireSection wire) => _wire.OnHit(wire);

    public void BreakStructure(BattleStructure structure)
    {
        _structures.Dust = DustCloud;
        _structures.OnBroken(structure);
    }

    public void SyncDamage(float dt)
    {
        _structures.Burst = _trees.Burst = _trenches.Burst = DirtBurst;
        using (PerfProbe.Time(PerfSection.FieldSync_Wire)) _wire.Sync();
        _structures.Sync(dt);
        _trees.Sync(dt);
        _trenches.Sync(dt);
        foreach (var hasty in _hastyNodes.Values) hasty.Sync(dt);
    }

    public void SpawnCrater(Vector3 worldPos, float radius)
    {
        _craters.SpawnCrater(worldPos, radius);
        _trenches.OnShell(worldPos, radius);
        _structures.OnShell(worldPos, radius);
        foreach (var hasty in _hastyNodes.Values) hasty.OnShell(worldPos, radius);
    }

    public void UpdateObjectiveVisuals(float battleTime) => _objectives.UpdateVisuals(battleTime);
}
