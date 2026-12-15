using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Battle;

/// <summary>
/// Renders one regiment as MultiMesh soldiers (one MultiMesh per stance variant), terrain-grounded in a
/// deterministic loose-order formation with per-soldier yaw, lean, height and staggered idle/march motion.
/// </summary>
public partial class RegimentView : Node3D
{
    public SquadState Squad { get; }
    private readonly Decal _selectionRing = new();
    private readonly Label3D _banner = new();
    private MultiMesh[] _variants = Array.Empty<MultiMesh>();
    private SoldierSlot[] _slots = Array.Empty<SoldierSlot>();
    private int[] _indexInVariant = Array.Empty<int>();
    private readonly List<Node3D> _attachments = new();
    private Vec2 _lastPos;
    private float _marchHold;
    private ulong _lastTicks;

    public RegimentView(SquadState squad) => Squad = squad;

    public override void _Ready()
    {
        var def = Squad.Def;
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));

        int variantCount = UnitAssetLoader.VariantCount(def);
        _slots = FormationLayout.Build(def.ModelCount, FormationLayout.Seed(Squad.Id), variantCount);
        _indexInVariant = new int[_slots.Length];
        var perVariant = new int[variantCount];
        for (int i = 0; i < _slots.Length; i++)
            _indexInVariant[i] = perVariant[_slots[i].Variant]++;

        _variants = new MultiMesh[variantCount];
        for (int v = 0; v < variantCount; v++)
        {
            _variants[v] = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = UnitAssetLoader.GetUnitMesh(def, v), // custom .glb if present, else procedural uniform
                InstanceCount = perVariant[v],
            };
            AddChild(new MultiMeshInstance3D { Multimesh = _variants[v], Layers = 2 }); // decals (cull mask 1) skip soldiers
        }

        if (UnitAttachments.Has(def))
            for (int i = 0; i < def.ModelCount; i++)
            {
                var a = UnitAttachments.Create(def);
                _attachments.Add(a);
                AddChild(a);
            }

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

        _lastPos = Squad.Position;
        Sync(selected: false);
    }

    public void Sync(bool selected)
    {
        Visible = Squad.IsAlive;
        if (!Squad.IsAlive) return;

        ulong now = Time.GetTicksMsec();
        float dt = _lastTicks == 0 ? 0f : Math.Min(0.25f, (now - _lastTicks) / 1000f);
        _lastTicks = now;
        float t = now / 1000f;

        // March detection with a short hold so soldiers do not flicker between stride and idle.
        if (Squad.Position.DistanceTo(_lastPos) > 0.0005f) _marchHold = 0.3f;
        else _marchHold = Math.Max(0f, _marchHold - dt);
        _lastPos = Squad.Position;
        bool marching = _marchHold > 0f && !Squad.IsInTrench;
        float supp = Math.Clamp(Squad.Suppression / 100f, 0f, 1f);
        if (Squad.Def.Has(UnitTrait.Unbreakable)) supp = 0f; // golems and revenants do not cower

        float centerY = TerrainTextures.SampleHeight(Squad.Position.X, Squad.Position.Z);
        var center = new Vector3(Squad.Position.X, centerY, Squad.Position.Z);
        float yaw = Mathf.Atan2(Squad.Facing.X, Squad.Facing.Z);
        var baseRot = Basis.FromEuler(new Vector3(0f, yaw, 0f));

        int alive = Math.Min(Squad.AliveModels, _slots.Length);
        var visible = new int[_variants.Length];
        for (int i = 0; i < alive; i++)
        {
            ref readonly var s = ref _slots[i];
            Vector3 offset = baseRot * new Vector3(s.X, 0f, s.Z);
            float wx = Squad.Position.X + offset.X;
            float wz = Squad.Position.Z + offset.Z;
            float wy = TerrainTextures.SampleHeight(wx, wz);

            var (bob, roll, pitch, breath) = FormationLayout.Animate(s, t, marching, supp);
            var rot = Basis.FromEuler(new Vector3(pitch + s.LeanZ, yaw + s.Yaw, roll + s.LeanX))
                .Scaled(new Vector3(s.HeightScale, s.HeightScale * breath, s.HeightScale));
            var xf = new Transform3D(rot, new Vector3(wx, wy + bob, wz));
            _variants[s.Variant].SetInstanceTransform(_indexInVariant[i], xf);
            visible[s.Variant]++;

            if (i < _attachments.Count)
            {
                _attachments[i].Visible = true;
                _attachments[i].GlobalTransform = new Transform3D(rot.Orthonormalized(), xf * UnitAttachments.LocalOffset(Squad.Def));
            }
        }
        for (int v = 0; v < _variants.Length; v++) _variants[v].VisibleInstanceCount = visible[v];
        for (int i = alive; i < _attachments.Count; i++) _attachments[i].Visible = false;

        _selectionRing.Visible = selected;
        _selectionRing.Position = center;
        _banner.Position = center + new Vector3(0f, Squad.Def.VisualTag == "ah_golem" ? 4.4f : 2.95f, 0f);
        string state = Squad.IsRouted ? " [ROUTED]" : (Squad.IsInTrench ? " [TRENCH]" : "");
        _banner.Text = $"{Squad.Def.Name} ({alive}/{Squad.Def.ModelCount}){state}";
    }
}
