using Godot;

namespace OverTheVeil.Battle;

/// <summary>3D tactical preview showing formation frontage width and facing arrow on right-click drag.</summary>
public partial class OrderPreviewArrow : Node3D
{
    private MeshInstance3D _widthBar = null!;
    private MeshInstance3D _shaft = null!;
    private MeshInstance3D _wingLeft = null!;
    private MeshInstance3D _wingRight = null!;

    public override void _Ready()
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.98f, 0.85f, 0.38f),
            EmissionEnabled = true,
            Emission = new Color(0.98f, 0.82f, 0.30f),
            EmissionEnergyMultiplier = 1.4f,
            Roughness = 0.3f,
        };

        _widthBar = MakePart(new BoxMesh { Size = new Vector3(1f, 0.10f, 0.26f) }, mat);
        _shaft = MakePart(new BoxMesh { Size = new Vector3(0.24f, 0.10f, 3.2f) }, mat);
        _wingLeft = MakePart(new BoxMesh { Size = new Vector3(0.22f, 0.10f, 1.35f) }, mat);
        _wingRight = MakePart(new BoxMesh { Size = new Vector3(0.22f, 0.10f, 1.35f) }, mat);
        Visible = false;
    }

    private MeshInstance3D MakePart(Mesh mesh, Material mat)
    {
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(mi);
        return mi;
    }

    public void ShowPreview(Vec2 origin, Vec2 facingDir, float width)
    {
        Visible = true;
        float y = TerrainTextures.SampleHeight(origin.X, origin.Z) + 0.18f;
        Position = new Vector3(origin.X, y, origin.Z);
        Rotation = new Vector3(0f, Mathf.Atan2(facingDir.X, facingDir.Z), 0f);

        _widthBar.Scale = new Vector3(Math.Max(4f, width), 1f, 1f);
        _shaft.Position = new Vector3(0f, 0f, 1.75f);
        _wingLeft.Position = new Vector3(-0.44f, 0f, 2.95f);
        _wingLeft.Rotation = new Vector3(0f, -0.65f, 0f);
        _wingRight.Position = new Vector3(0.44f, 0f, 2.95f);
        _wingRight.Rotation = new Vector3(0f, 0.65f, 0f);
    }

    public void HidePreview() => Visible = false;
}
