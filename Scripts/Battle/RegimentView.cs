using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>Renders one regiment via MultiMeshInstance3D, selection ring, and floating banner.</summary>
public partial class RegimentView : Node3D
{
    public SquadState Squad { get; }
    private readonly MultiMeshInstance3D _multiMeshNode = new();
    private readonly MultiMesh _multiMesh = new();
    private readonly MeshInstance3D _selectionRing = new();
    private readonly Label3D _banner = new();

    public RegimentView(SquadState squad) => Squad = squad;

    public override void _Ready()
    {
        var def = Squad.Def;
        var primary = UiKit.ToColor(NationInfo.PrimaryColor(def.Nation));
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));

        _multiMesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
        _multiMesh.Mesh = UnitMeshBuilder.GetMesh(def);
        _multiMesh.InstanceCount = def.ModelCount;

        _multiMeshNode.Multimesh = _multiMesh;
        _multiMeshNode.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = primary,
            Roughness = 0.65f,
            EmissionEnabled = def.IsSupernatural,
            Emission = def.IsSupernatural ? accent : Colors.Black,
            EmissionEnergyMultiplier = def.IsSupernatural ? 0.55f : 0f,
        };
        AddChild(_multiMeshNode);

        _selectionRing.Mesh = new TorusMesh { InnerRadius = 2.6f, OuterRadius = 2.85f };
        _selectionRing.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = accent,
            EmissionEnabled = true,
            Emission = accent,
            EmissionEnergyMultiplier = 0.8f,
        };
        _selectionRing.Visible = false;
        AddChild(_selectionRing);

        _banner.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        _banner.FontSize = 30;
        _banner.PixelSize = 0.015f;
        _banner.Modulate = def.IsSupernatural ? accent.Lightened(0.2f) : UiKit.Parchment;
        _banner.OutlineSize = 6;
        AddChild(_banner);

        Sync(selected: false);
    }

    public void Sync(bool selected)
    {
        Visible = Squad.IsAlive;
        if (!Squad.IsAlive) return;

        var center = new Vector3(Squad.Position.X, 0f, Squad.Position.Z);
        float yaw = Mathf.Atan2(Squad.Facing.X, Squad.Facing.Z);
        var rot = Basis.FromEuler(new Vector3(0f, yaw, 0f));

        int alive = Squad.AliveModels;
        _multiMesh.VisibleInstanceCount = alive;

        int cols = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(Squad.Def.ModelCount * 2.2f)));
        float spacing = Squad.Def.ModelCount <= 6 ? 2.4f : 1.05f;
        int rows = (int)MathF.Ceiling((float)Squad.Def.ModelCount / cols);

        for (int i = 0; i < alive; i++)
        {
            int r = i / cols;
            int c = i % cols;
            float localX = (c - (cols - 1) * 0.5f) * spacing;
            float localZ = ((rows - 1) * 0.5f - r) * spacing;
            Vector3 worldPos = center + rot * new Vector3(localX, 0f, localZ);
            _multiMesh.SetInstanceTransform(i, new Transform3D(rot, worldPos));
        }

        _selectionRing.Visible = selected;
        _selectionRing.Position = center + new Vector3(0f, 0.08f, 0f);
        _banner.Position = center + new Vector3(0f, Squad.Def.VisualTag == "ah_golem" ? 4.2f : 2.6f, 0f);
        string state = Squad.IsRouted ? " [ROUTED]" : (Squad.IsInTrench ? " [TRENCH]" : "");
        _banner.Text = $"{Squad.Def.Name} ({alive}/{Squad.Def.ModelCount}){state}";
    }
}
