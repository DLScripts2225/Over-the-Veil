using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>Renders one regiment via multi-material MultiMeshInstance3D, terrain-grounded with natural formation jitter.</summary>
public partial class RegimentView : Node3D
{
    public SquadState Squad { get; }
    private readonly MultiMeshInstance3D _multiMeshNode = new();
    private readonly MultiMesh _multiMesh = new();
    private readonly Decal _selectionRing = new();
    private readonly Label3D _banner = new();

    public RegimentView(SquadState squad) => Squad = squad;

    public override void _Ready()
    {
        var def = Squad.Def;
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));

        _multiMesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
        _multiMesh.Mesh = UnitAssetLoader.GetUnitMesh(def); // custom .glb if present, else procedural historical uniform
        _multiMesh.InstanceCount = def.ModelCount;

        _multiMeshNode.Multimesh = _multiMesh;
        _multiMeshNode.Layers = 2; // keep ground decals (cull mask 1) off the soldiers
        AddChild(_multiMeshNode);

        // Painted ground ring (decal) instead of a floating neon torus.
        _selectionRing.Size = new Vector3(5.8f, 5f, 5.8f);
        _selectionRing.TextureAlbedo = DecalTextures.Reticle();
        _selectionRing.TextureEmission = DecalTextures.Reticle();
        _selectionRing.Modulate = new Color(accent.Lightened(0.2f), 0.85f);
        _selectionRing.EmissionEnergy = 0.25f;
        _selectionRing.AlbedoMix = 0.5f;
        _selectionRing.CullMask = 1;
        _selectionRing.Visible = false;
        AddChild(_selectionRing);

        _banner.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        _banner.FontSize = 24;
        _banner.PixelSize = 0.011f;
        _banner.Modulate = def.IsSupernatural ? accent.Lightened(0.25f) : UiKit.Parchment;
        _banner.OutlineSize = 7;
        AddChild(_banner);

        Sync(selected: false);
    }

    public void Sync(bool selected)
    {
        Visible = Squad.IsAlive;
        if (!Squad.IsAlive) return;

        float centerY = TerrainTextures.SampleHeight(Squad.Position.X, Squad.Position.Z);
        var center = new Vector3(Squad.Position.X, centerY, Squad.Position.Z);
        float yaw = Mathf.Atan2(Squad.Facing.X, Squad.Facing.Z);
        var baseRot = Basis.FromEuler(new Vector3(0f, yaw, 0f));

        int alive = Squad.AliveModels;
        _multiMesh.VisibleInstanceCount = alive;

        int cols = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(Squad.Def.ModelCount * 2.4f)));
        float spacing = Squad.Def.ModelCount <= 6 ? 2.6f : 1.05f;
        int rows = (int)MathF.Ceiling((float)Squad.Def.ModelCount / cols);

        for (int i = 0; i < alive; i++)
        {
            int r = i / cols;
            int c = i % cols;
            // Subtle organic Total War formation jitter (deterministic per soldier)
            float jx = (Hash(i * 17 + Squad.SpecIndex) - 0.5f) * (Squad.Def.ModelCount > 6 ? 0.22f : 0.08f);
            float jz = (Hash(i * 31 + Squad.SpecIndex) - 0.5f) * (Squad.Def.ModelCount > 6 ? 0.22f : 0.08f);
            float jYaw = (Hash(i * 53 + Squad.SpecIndex) - 0.5f) * 0.22f;

            float localX = (c - (cols - 1) * 0.5f) * spacing + jx;
            float localZ = ((rows - 1) * 0.5f - r) * spacing + jz;
            Vector3 offset = baseRot * new Vector3(localX, 0f, localZ);
            float wx = Squad.Position.X + offset.X;
            float wz = Squad.Position.Z + offset.Z;
            float wy = TerrainTextures.SampleHeight(wx, wz);

            var rot = Basis.FromEuler(new Vector3(0f, yaw + jYaw, 0f));
            _multiMesh.SetInstanceTransform(i, new Transform3D(rot, new Vector3(wx, wy, wz)));
        }

        _selectionRing.Visible = selected;
        _selectionRing.Position = center;
        _banner.Position = center + new Vector3(0f, Squad.Def.VisualTag == "ah_golem" ? 4.4f : 2.95f, 0f);
        string state = Squad.IsRouted ? " [ROUTED]" : (Squad.IsInTrench ? " [TRENCH]" : "");
        _banner.Text = $"{Squad.Def.Name} ({alive}/{Squad.Def.ModelCount}){state}";
    }

    private static float Hash(int n)
    {
        n = (n ^ 61) ^ (n >> 16);
        n += n << 3;
        n ^= n >> 4;
        n *= 0x27d4eb2d;
        n ^= n >> 15;
        return (n & 0xFFFF) / 65535f;
    }
}
