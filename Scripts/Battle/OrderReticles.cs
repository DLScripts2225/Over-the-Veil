using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// A pool of markers projected onto the ground (never onto soldiers, who are on visual layer 2), and the dots that show
/// where men would line up in cover. Filled afresh every frame between <see cref="Begin"/> and <see cref="End"/>.
/// </summary>
public partial class OrderReticles : Node3D
{
    private const int MaxDots = 512;
    private readonly List<Decal> _pool = new();
    private MultiMesh _dots = null!;
    private int _used, _dotCount;

    public override void _Ready()
    {
        foreach (var mark in Enum.GetValues<OrderMark>()) OrderStyle.Texture(mark); // drawn now, not at the first order
        OrderStyle.FiringArc();
        OrderStyle.RangeCircle();
        OrderStyle.SmokeDisc();
        _dots = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.17f, Height = 0.02f, RadialSegments = 10, Rings = 0 },
            InstanceCount = MaxDots,
            VisibleInstanceCount = 0,
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _dots,
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(OrderStyle.AntiqueBrass.Lightened(0.25f), 0.85f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                NoDepthTest = true, // seen through the near wall of a trench
            },
        });
    }

    public void Begin() => _used = _dotCount = 0;

    public void Mark(OrderMark mark, Vec2 at, Vec2 facing, float halfWidth, float halfDepth, float alpha) =>
        Place(OrderStyle.Texture(mark), new Color(OrderStyle.Colour(mark), alpha), at, facing, halfWidth, halfDepth);

    public void Place(Texture2D texture, Color colour, Vec2 at, Vec2 facing, float halfWidth, float halfDepth)
    {
        if (_used == _pool.Count)
        {
            var fresh = new Decal { CullMask = 1, AlbedoMix = 0.8f, EmissionEnergy = 0.3f, UpperFade = 0.3f, LowerFade = 0.3f };
            AddChild(fresh);
            _pool.Add(fresh);
        }
        var decal = _pool[_used++];
        if (decal.TextureAlbedo != texture) decal.TextureAlbedo = decal.TextureEmission = texture;
        decal.Modulate = colour;
        decal.Size = new Vector3(halfWidth * 2f, 7f, halfDepth * 2f);
        decal.Position = new Vector3(at.X, TerrainTextures.SampleHeight(at.X, at.Z), at.Z);
        decal.Rotation = new Vector3(0f, MathF.Atan2(facing.X, facing.Z), 0f);
        decal.Visible = true;
    }

    public void Men(WorldSoldierSlot[] places)
    {
        foreach (var p in places)
        {
            if (_dotCount >= MaxDots) return;
            _dots.SetInstanceTransform(_dotCount++, new Transform3D(Basis.Identity, new Vector3(p.X, TerrainTextures.SampleHeight(p.X, p.Z) + 0.1f, p.Z)));
        }
    }

    public void End()
    {
        for (int i = _used; i < _pool.Count; i++) _pool[i].Visible = false;
        _dots.VisibleInstanceCount = _dotCount;
    }
}
