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

    public void Build(BattleSim sim)
    {
        BattleAtmosphere.Build(this);
        AddChild(TerrainMeshBuilder.Build());
        TrenchBuilder.Build(this);
        ScatterBuilder.Build(this, sim.Objectives);
        BattleParticles.Build(this);

        _objectives = new ObjectiveMarkers { Name = "Objectives" };
        AddChild(_objectives);
        _objectives.Build(sim.Objectives);
    }

    public void UpdateObjectiveVisuals() => _objectives.UpdateVisuals();
}
