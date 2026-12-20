using Godot;

namespace OverTheVeil.Battle;

/// <summary>
/// Assembles the Verdun battlefield: overcast atmosphere, adaptive heightmap with craters and zigzag
/// trenches, modular trench dressing, MultiMesh debris scatter, smoke/ember particles and diegetic
/// objective markers. Each concern lives in its own builder.
/// </summary>
public partial class BattlefieldGenerator : Node3D
{
    private ObjectiveMarkers _objectives = null!;
    private DynamicCraterPool _craters = null!;
    private Node3D _hastyTrenchesRoot = null!;
    private readonly Dictionary<string, Node3D> _hastyNodes = new();

    public void Build(BattleSim sim)
    {
        TerrainField.ClearDynamicCraters();
        BattleAtmosphere.Build(this);
        AddChild(TerrainMeshBuilder.Build());
        TrenchBuilder.Build(this);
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
        var node = TrenchBuilder.BuildHastyTrenchMesh(tr);
        _hastyTrenchesRoot.AddChild(node);
        _hastyNodes[tr.Id] = node;
    }

    public void SyncHastyTrenches(BattleSim sim)
    {
        foreach (var tr in sim.Trenches)
        {
            if (!tr.IsHasty) continue;
            if (_hastyNodes.TryGetValue(tr.Id, out var node))
                node.Visible = !tr.IsDestroyed;
        }
    }

    public void SpawnCrater(Vector3 worldPos, float radius) => _craters.SpawnCrater(worldPos, radius);

    public void UpdateObjectiveVisuals(float battleTime) => _objectives.UpdateVisuals(battleTime);
}
