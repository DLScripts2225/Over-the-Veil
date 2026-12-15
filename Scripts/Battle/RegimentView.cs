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
    private readonly RegimentBars _bars = new();
    private readonly Action<Vector3>? _onCasualty;
    private MultiMesh[] _variants = Array.Empty<MultiMesh>();
    private bool _isRigged;
    private readonly List<Node3D> _riggedNodes = new();
    private readonly List<AnimationPlayer?> _riggedAnimPlayers = new();
    private string?[] _activeClip = Array.Empty<string?>();
    private SoldierSlot[] _slots = Array.Empty<SoldierSlot>();
    private bool[] _fallen = Array.Empty<bool>();
    private float[] _fallAnim = Array.Empty<float>();
    private Vector3[] _fallenPos = Array.Empty<Vector3>();
    private float[] _fallenYaw = Array.Empty<float>();
    private int _prevAlive;
    private readonly List<Node3D> _attachments = new();
    private Vec2 _lastPos;
    private float _marchHold;
    private ulong _lastTicks;

    public RegimentView(SquadState squad, Action<Vector3>? onCasualty = null)
    {
        Squad = squad;
        _onCasualty = onCasualty;
    }

    public override void _Ready()
    {
        var def = Squad.Def;
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));

        int variantCount = UnitAssetLoader.VariantCount(def);
        _slots = FormationLayout.Build(def.ModelCount, FormationLayout.Seed(Squad.Id), variantCount);
        _fallen = new bool[_slots.Length];
        _fallAnim = new float[_slots.Length];
        _fallenPos = new Vector3[_slots.Length];
        _fallenYaw = new float[_slots.Length];
        _prevAlive = Math.Min(Squad.AliveModels, _slots.Length);

        _isRigged = UnitAssetLoader.IsRiggedScene(def);
        if (_isRigged)
        {
            _activeClip = new string?[_slots.Length];
            for (int i = 0; i < _slots.Length; i++)
            {
                var inst = UnitAssetLoader.InstantiateRigged(def);
                if (inst is null) continue;
                AddChild(inst);
                _riggedNodes.Add(inst);
                _riggedAnimPlayers.Add(FindAnimationPlayer(inst));
            }
        }
        else
        {
            var perVariant = new int[variantCount];
            for (int i = 0; i < _slots.Length; i++)
                perVariant[_slots[i].Variant]++;

            _variants = new MultiMesh[variantCount];
            for (int v = 0; v < variantCount; v++)
            {
                _variants[v] = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    Mesh = UnitAssetLoader.GetUnitMesh(def, v), // custom static .glb if present, else procedural uniform
                    InstanceCount = perVariant[v],
                };
                AddChild(new MultiMeshInstance3D { Multimesh = _variants[v], Layers = 2 }); // decals (cull mask 1) skip soldiers
            }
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
        AddChild(_bars);

        _lastPos = Squad.Position;
        Sync(selected: false);
    }

    public void Sync(bool selected)
    {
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
        if (alive < _prevAlive)
        {
            for (int i = alive; i < _prevAlive; i++)
            {
                ref readonly var s = ref _slots[i];
                Vector3 offset = baseRot * new Vector3(s.X, 0f, s.Z);
                float wx = Squad.Position.X + offset.X;
                float wz = Squad.Position.Z + offset.Z;
                float wy = TerrainTextures.SampleHeight(wx, wz);
                _fallen[i] = true;
                _fallAnim[i] = 0f;
                _fallenPos[i] = new Vector3(wx, wy, wz);
                _fallenYaw[i] = yaw + s.Yaw;
                _onCasualty?.Invoke(new Vector3(wx, wy + 0.55f, wz));
            }
        }
        else if (alive > _prevAlive)
        {
            for (int i = _prevAlive; i < alive; i++) _fallen[i] = false;
        }
        _prevAlive = alive;

        if (_isRigged)
        {
            SyncRigged(dt, alive, yaw, baseRot, marching, supp);
        }
        else
        {
            var visible = new int[_variants.Length];
            for (int i = 0; i < _slots.Length; i++)
            {
                ref readonly var s = ref _slots[i];
                if (i < alive)
                {
                    Vector3 offset = baseRot * new Vector3(s.X, 0f, s.Z);
                    float wx = Squad.Position.X + offset.X;
                    float wz = Squad.Position.Z + offset.Z;
                    float wy = TerrainTextures.SampleHeight(wx, wz);

                    var (bob, roll, pitch, breath) = FormationLayout.Animate(s, t, marching, supp);
                    var rot = Basis.FromEuler(new Vector3(pitch + s.LeanZ, yaw + s.Yaw, roll + s.LeanX))
                        .Scaled(new Vector3(s.HeightScale, s.HeightScale * breath, s.HeightScale));
                    var xf = new Transform3D(rot, new Vector3(wx, wy + bob, wz));
                    _variants[s.Variant].SetInstanceTransform(visible[s.Variant]++, xf);

                    if (i < _attachments.Count)
                    {
                        _attachments[i].Visible = true;
                        _attachments[i].GlobalTransform = new Transform3D(rot.Orthonormalized(), xf * UnitAttachments.LocalOffset(Squad.Def));
                    }
                }
                else if (_fallen[i])
                {
                    _fallAnim[i] = Math.Min(1f, _fallAnim[i] + dt * 3.2f);
                    float a = _fallAnim[i];
                    float fallPitch = a * a * 1.48f;
                    float dropY = 0.12f * (1f - a) + 0.08f;
                    var rot = Basis.FromEuler(new Vector3(fallPitch, _fallenYaw[i], 0.25f * a))
                        .Scaled(new Vector3(s.HeightScale, s.HeightScale, s.HeightScale));
                    var xf = new Transform3D(rot, _fallenPos[i] + new Vector3(0f, dropY, 0f));
                    _variants[s.Variant].SetInstanceTransform(visible[s.Variant]++, xf);
                }
            }
            for (int v = 0; v < _variants.Length; v++) _variants[v].VisibleInstanceCount = visible[v];
        }
        for (int i = alive; i < _attachments.Count; i++) _attachments[i].Visible = false;

        _selectionRing.Visible = Squad.IsAlive && selected;
        _selectionRing.Position = center;
        _banner.Visible = Squad.IsAlive;
        float bannerY = Squad.Def.VisualTag == "ah_golem" ? 4.65f : 3.25f;
        _banner.Position = center + new Vector3(0f, bannerY, 0f);
        string state = Squad.IsRouted ? " [ROUTED]" : (Squad.IsInTrench ? " [TRENCH]" : "");
        _banner.Text = $"{Squad.Def.Name} ({alive}/{Squad.Def.ModelCount}){state}";
        _bars.UpdateState(center + new Vector3(0f, bannerY - 0.36f, 0f), Squad);
    }

    private void SyncRigged(float dt, int alive, float yaw, Basis baseRot, bool marching, float supp)
    {
        bool isFiring = Squad.FireFlashTimer > 0f;
        bool isMelee = isFiring && Squad.LastFireWasMelee;
        bool isCrouched = Squad.IsInTrench || supp >= 0.45f;

        for (int i = 0; i < _riggedNodes.Count; i++)
        {
            var node = _riggedNodes[i];
            if (i >= alive && !_fallen[i]) { node.Visible = false; continue; }
            node.Visible = true;

            ref readonly var s = ref _slots[i];
            var animState = UnitAnimationMap.DetermineState(i >= alive, marching, isFiring, isMelee, isCrouched);
            string? clip = DriveRiggedAnimation(i, _riggedAnimPlayers[i], animState);

            if (i < alive)
            {
                Vector3 offset = baseRot * new Vector3(s.X, 0f, s.Z);
                float wx = Squad.Position.X + offset.X;
                float wz = Squad.Position.Z + offset.Z;
                float wy = TerrainTextures.SampleHeight(wx, wz);
                var rot = Basis.FromEuler(new Vector3(0f, yaw + s.Yaw, 0f)).Scaled(Vector3.One * s.HeightScale);
                var xf = new Transform3D(rot, new Vector3(wx, wy, wz));
                node.Transform = xf;

                if (i < _attachments.Count)
                {
                    _attachments[i].Visible = true;
                    _attachments[i].GlobalTransform = new Transform3D(rot.Orthonormalized(), xf * UnitAttachments.LocalOffset(Squad.Def));
                }
            }
            else
            {
                _fallAnim[i] = Math.Min(1f, _fallAnim[i] + dt * 3.2f);
                if (clip is not null)
                {
                    node.Transform = new Transform3D(Basis.FromEuler(new Vector3(0f, _fallenYaw[i], 0f)).Scaled(Vector3.One * s.HeightScale), _fallenPos[i]);
                }
                else
                {
                    float a = _fallAnim[i];
                    var rot = Basis.FromEuler(new Vector3(a * a * 1.48f, _fallenYaw[i], 0.25f * a)).Scaled(Vector3.One * s.HeightScale);
                    node.Transform = new Transform3D(rot, _fallenPos[i] + new Vector3(0f, 0.12f * (1f - a) + 0.08f, 0f));
                }
            }
        }
    }

    private string? DriveRiggedAnimation(int slotIndex, AnimationPlayer? ap, UnitAnimState state)
    {
        if (ap is null) return null;
        string? clip = UnitAnimationMap.ResolveClip(ap.GetAnimationList(), state);
        if (clip is null) return null;
        if (_activeClip[slotIndex] == clip) return clip;

        _activeClip[slotIndex] = clip;
        var anim = ap.GetAnimation(clip);
        if (anim is not null)
            anim.LoopMode = UnitAnimationMap.ShouldLoop(state) ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;

        ap.Play(clip, customBlend: 0.15f);
        if (UnitAnimationMap.ShouldLoop(state) && anim is not null && anim.Length > 0.1f)
            ap.Seek((slotIndex * 0.17f) % anim.Length, update: true);
        return clip;
    }

    private static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer ap) return ap;
        foreach (Node c in node.GetChildren())
        {
            var found = FindAnimationPlayer(c);
            if (found is not null) return found;
        }
        return null;
    }
}
