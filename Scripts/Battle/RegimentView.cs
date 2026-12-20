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
    public bool UseWorldLabels { get; set; } = false;
    private readonly Decal _selectionRing = new();
    private Label3D? _banner;
    private RegimentBars? _bars;
    private readonly Action<Vector3>? _onCasualty;
    private readonly UnitGroundShadowPool? _shadowPool;
    private MarkIvTankEffects? _tankEffects;
    private float _prevTotalHp;
    private float _recoilTimer;
    private float _flinchTimer;
    private MultiMesh[] _variants = Array.Empty<MultiMesh>();
    private int[] _visibleCounts = Array.Empty<int>();
    private bool _isRigged;
    private readonly List<Node3D> _riggedNodes = new();
    private readonly List<AnimationPlayer?> _riggedAnimPlayers = new();
    private string?[] _activeClip = Array.Empty<string?>();
    private SoldierSlot[] _slots = Array.Empty<SoldierSlot>();
    private SoldierSlot[] _openSlots = Array.Empty<SoldierSlot>();
    private SoldierSlot[] _trenchSlots = Array.Empty<SoldierSlot>();
    private float[] _interpSlotX = Array.Empty<float>();
    private float[] _interpSlotZ = Array.Empty<float>();
    private float[] _slotY = Array.Empty<float>();
    private bool _heightsDirty = true;
    private Vector2 _lastHeightPos;
    private float _lastHeightYaw;
    private float _centerY;
    private Vector2 _visualPos;
    private bool _visualPosInit;
    private string _lastBannerText = "";
    private bool[] _fallen = Array.Empty<bool>();
    private float[] _fallAnim = Array.Empty<float>();
    private Vector3[] _fallenPos = Array.Empty<Vector3>();
    private float[] _fallenYaw = Array.Empty<float>();
    private Transform3D[] _fallenFinalXf = Array.Empty<Transform3D>();
    private bool[] _fallenSettled = Array.Empty<bool>();
    private int _prevAlive;
    private readonly List<Node3D> _attachments = new();
    private Vec2 _lastPos;
    private float _marchHold;
    private float _walkPhase;
    private float _visualYaw;
    private bool _yawInit;
    private ulong _lastTicks;

    public RegimentView(SquadState squad, Action<Vector3>? onCasualty = null, UnitGroundShadowPool? shadowPool = null)
    {
        Squad = squad;
        _onCasualty = onCasualty;
        _shadowPool = shadowPool;
        _prevTotalHp = squad.TotalHp;
    }

    public override void _Ready()
    {
        var def = Squad.Def;
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));

        int variantCount = UnitAssetLoader.VariantCount(def);
        uint seed = FormationLayout.Seed(Squad.Id);
        _openSlots = FormationLayout.Build(def.ModelCount, seed, variantCount);
        _trenchSlots = FormationLayout.BuildTrenchLine(def.ModelCount, seed, variantCount);
        _slots = _openSlots;
        _fallen = new bool[_slots.Length];
        _fallAnim = new float[_slots.Length];
        _fallenPos = new Vector3[_slots.Length];
        _fallenYaw = new float[_slots.Length];
        _fallenFinalXf = new Transform3D[_slots.Length];
        _fallenSettled = new bool[_slots.Length];
        _prevAlive = Math.Min(Squad.AliveModels, _slots.Length);

        _isRigged = UnitAssetLoader.IsRiggedScene(def);
        _slots = (Squad.CurrentCover == CoverState.Trench && !Squad.Def.Has(UnitTrait.Armored) && !Squad.Def.Has(UnitTrait.Artillery))
            ? _trenchSlots
            : _openSlots;
        _interpSlotX = new float[_slots.Length];
        _interpSlotZ = new float[_slots.Length];
        _slotY = new float[_slots.Length];
        _heightsDirty = true;
        for (int i = 0; i < _slots.Length; i++)
        {
            _interpSlotX[i] = _slots[i].X;
            _interpSlotZ[i] = _slots[i].Z;
        }
        _visualPos = new Vector2(Squad.Position.X, Squad.Position.Z);
        _visualPosInit = true;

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
            _visibleCounts = new int[variantCount];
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

        if (def.VisualTag == "gb_tank")
        {
            _tankEffects = new MarkIvTankEffects { Name = "MarkIvEffects" };
            AddChild(_tankEffects);
        }

        // Painted ground ring (decal) instead of a floating neon torus.
        _selectionRing.Size = new Vector3(5.8f, 5f, 5.8f);
        _selectionRing.TextureAlbedo = DecalTextures.Reticle();
        _selectionRing.TextureEmission = DecalTextures.Reticle();
        _selectionRing.Modulate = new Color(accent.Lightened(0.2f), 0.85f);
        _selectionRing.EmissionEnergy = 0.35f;
        _selectionRing.AlbedoMix = 0.5f;
        _selectionRing.CullMask = 1;
        _selectionRing.Visible = false;
        AddChild(_selectionRing);

        if (UseWorldLabels) EnsureWorldLabels();

        _lastPos = Squad.Position;
        Sync(selected: false);
    }

    private void EnsureWorldLabels()
    {
        if (_banner is not null && _bars is not null) return;
        var def = Squad.Def;
        var accent = UiKit.ToColor(NationInfo.AccentColor(def.Nation));
        _banner = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24,
            PixelSize = 0.011f,
            Modulate = def.IsSupernatural ? accent.Lightened(0.25f) : UiKit.Parchment,
            OutlineSize = 7,
        };
        _bars = new RegimentBars();
        AddChild(_banner);
        AddChild(_bars);
    }

    public void Sync(bool selected)
    {
        ulong now = Time.GetTicksMsec();
        float dt = _lastTicks == 0 ? 0f : Math.Min(0.25f, (now - _lastTicks) / 1000f);
        _lastTicks = now;
        float t = now / 1000f;

        // March detection with a short hold so soldiers do not flicker between stride and idle.
        float moved = Squad.Position.DistanceTo(_lastPos);
        if (moved > 0.0005f || Squad.CurrentSpeed > 0.12f) _marchHold = 0.22f;
        else _marchHold = Math.Max(0f, _marchHold - dt);
        _lastPos = Squad.Position;

        float groundSpeed = Squad.CurrentSpeed > 0.001f
            ? Squad.CurrentSpeed
            : (dt > 1e-4f ? moved / dt : 0f);
        bool isTank = Squad.Def.VisualTag == "gb_tank";
        bool isArtillery = Squad.Def.Has(UnitTrait.Artillery);
        bool isGolem = Squad.Def.VisualTag == "ah_golem";
        bool isVehicle = isArtillery || isTank;
        float speedRatio = (Squad.IsInTrench || isVehicle)
            ? 0f
            : Math.Clamp(groundSpeed / Math.Max(1f, Squad.Def.Speed), 0f, 1.5f);
        bool marching = (_marchHold > 0f || speedRatio > 0.08f) && !Squad.IsInTrench;
        _walkPhase += groundSpeed * dt * 2.2f;

        float supp = Math.Clamp(Squad.Suppression / 100f, 0f, 1f);
        if (Squad.Def.Has(UnitTrait.Unbreakable)) supp = 0f; // golems and revenants do not cower

        if (!_visualPosInit) { _visualPos = new Vector2(Squad.Position.X, Squad.Position.Z); _visualPosInit = true; }
        else
        {
            float posLerp = Math.Clamp(dt * 18f, 0f, 1f);
            _visualPos = new Vector2(
                Mathf.Lerp(_visualPos.X, Squad.Position.X, posLerp),
                Mathf.Lerp(_visualPos.Y, Squad.Position.Z, posLerp));
        }
        float targetYaw = Mathf.Atan2(Squad.Facing.X, Squad.Facing.Z);
        if (!_yawInit) { _visualYaw = targetYaw; _yawInit = true; }
        else _visualYaw = Mathf.LerpAngle(_visualYaw, targetYaw, Math.Clamp(dt * 10f, 0f, 1f));
        float yaw = _visualYaw;
        var baseRot = Basis.FromEuler(new Vector3(0f, yaw, 0f));

        int alive = Math.Min(Squad.AliveModels, _slots.Length);
        if (alive < _prevAlive)
        {
            for (int i = alive; i < _prevAlive; i++)
            {
                ref readonly var s = ref _slots[i];
                Vector3 offset = baseRot * new Vector3(_interpSlotX[i], 0f, _interpSlotZ[i]);
                float wx = _visualPos.X + offset.X;
                float wz = _visualPos.Y + offset.Z;
                float wy = TerrainTextures.SampleHeight(wx, wz);
                _fallen[i] = true;
                _fallAnim[i] = 0f;
                _fallenSettled[i] = false;
                _fallenPos[i] = new Vector3(wx, wy, wz);
                _fallenYaw[i] = yaw + s.Yaw;
                _onCasualty?.Invoke(new Vector3(wx, wy + 0.55f, wz));
            }
        }
        else if (alive > _prevAlive)
        {
            for (int i = _prevAlive; i < alive; i++)
            {
                _fallen[i] = false;
                _fallenSettled[i] = false;
            }
            _heightsDirty = true;
        }
        _prevAlive = alive;

        _slots = (Squad.CurrentCover == CoverState.Trench && !Squad.Def.Has(UnitTrait.Armored) && !Squad.Def.Has(UnitTrait.Artillery))
            ? _trenchSlots
            : _openSlots;
        bool slotsTransitioning = false;
        float slotLerp = Math.Clamp(dt * 4.5f, 0f, 1f);
        for (int i = 0; i < _slots.Length; i++)
        {
            float dx = _slots[i].X - _interpSlotX[i];
            float dz = _slots[i].Z - _interpSlotZ[i];
            if (dx * dx + dz * dz > 1e-6f)
            {
                slotsTransitioning = true;
                _interpSlotX[i] += dx * slotLerp;
                _interpSlotZ[i] += dz * slotLerp;
            }
        }

        bool posMoved = _heightsDirty || (_visualPos - _lastHeightPos).LengthSquared() > 1e-6f;
        bool yawChanged = _heightsDirty || MathF.Abs(yaw - _lastHeightYaw) > 1e-4f;
        bool sampleHeights = _heightsDirty || posMoved || yawChanged || slotsTransitioning;
        if (posMoved) _centerY = TerrainTextures.SampleHeight(_visualPos.X, _visualPos.Y);
        var center = new Vector3(_visualPos.X, _centerY, _visualPos.Y);

        if (Squad.FireFlashTimer > 0f && _recoilTimer <= 0.02f) _recoilTimer = 0.22f;
        if (Squad.TotalHp < _prevTotalHp - 0.1f) _flinchTimer = 0.24f;
        _prevTotalHp = Squad.TotalHp;
        _recoilTimer = Math.Max(0f, _recoilTimer - dt);
        _flinchTimer = Math.Max(0f, _flinchTimer - dt);
        float recoil01 = Math.Clamp(_recoilTimer / 0.22f, 0f, 1f);
        float flinch01 = Math.Clamp(_flinchTimer / 0.24f, 0f, 1f);

        if (_isRigged)
        {
            SyncRigged(dt, alive, yaw, baseRot, marching, speedRatio, supp, sampleHeights);
        }
        else
        {
            Array.Clear(_visibleCounts);
            for (int i = 0; i < _slots.Length; i++)
            {
                ref readonly var s = ref _slots[i];
                if (i < alive)
                {
                    Vector3 offset = baseRot * new Vector3(_interpSlotX[i], 0f, _interpSlotZ[i]);
                    float wx = _visualPos.X + offset.X;
                    float wz = _visualPos.Y + offset.Z;
                    float wy = sampleHeights ? (_slotY[i] = TerrainTextures.SampleHeight(wx, wz)) : _slotY[i];

                    Transform3D xf;
                    if (isTank)
                    {
                        var (tPitch, tRoll) = MarkIvTankVisuals.ComputeTerrainPitchRoll(wx, wz, yaw);
                        var tRot = Basis.FromEuler(new Vector3(tPitch, yaw, tRoll));
                        xf = new Transform3D(tRot, new Vector3(wx, wy, wz));
                        _tankEffects?.SyncTank(xf, yaw, Squad.IsAlive);
                        _shadowPool?.PlaceShadow(new Vector3(wx, wy, wz), 2.0f, 2.75f, yaw, 0.84f);
                    }
                    else
                    {
                        var (bob, roll, pitch, breath) = FormationLayout.Animate(
                            s, t, _walkPhase, speedRatio, supp,
                            inTrench: Squad.CurrentCover == CoverState.Trench && !isArtillery && !isGolem,
                            fireRecoil01: isArtillery ? recoil01 * 0.5f : recoil01,
                            hitFlinch01: isGolem ? flinch01 * 0.25f : flinch01);
                        var rot = Basis.FromEuler(new Vector3(pitch + s.LeanZ, yaw + s.Yaw, roll + s.LeanX))
                            .Scaled(new Vector3(s.HeightScale, s.HeightScale * breath, s.HeightScale));
                        xf = new Transform3D(rot, new Vector3(wx, wy + bob, wz));

                        if (isGolem) _shadowPool?.PlaceShadow(new Vector3(wx, wy, wz), 1.35f, 1.35f, yaw, 0.80f);
                        else if (isArtillery) _shadowPool?.PlaceShadow(new Vector3(wx, wy, wz), 1.25f, 1.45f, yaw, 0.72f);
                        else _shadowPool?.PlaceShadow(new Vector3(wx, wy, wz), 0.48f, 0.48f, yaw, 0.66f);
                    }
                    _variants[s.Variant].SetInstanceTransform(_visibleCounts[s.Variant]++, xf);

                    if (i < _attachments.Count)
                    {
                        _attachments[i].Visible = true;
                        _attachments[i].GlobalTransform = new Transform3D(xf.Basis.Orthonormalized(), xf * UnitAttachments.LocalOffset(Squad.Def));
                    }
                }
                else if (_fallen[i])
                {
                    Transform3D xf;
                    if (_fallenSettled[i])
                    {
                        xf = _fallenFinalXf[i];
                    }
                    else
                    {
                        _fallAnim[i] = Math.Min(1f, _fallAnim[i] + dt * 3.2f);
                        float a = _fallAnim[i];
                        float fallPitch = a * a * 1.48f;
                        float dropY = 0.12f * (1f - a) + 0.08f;
                        var rot = Basis.FromEuler(new Vector3(fallPitch, _fallenYaw[i], 0.25f * a))
                            .Scaled(new Vector3(s.HeightScale, s.HeightScale, s.HeightScale));
                        xf = new Transform3D(rot, _fallenPos[i] + new Vector3(0f, dropY, 0f));
                        if (a >= 1f)
                        {
                            _fallenFinalXf[i] = xf;
                            _fallenSettled[i] = true;
                        }
                    }
                    _variants[s.Variant].SetInstanceTransform(_visibleCounts[s.Variant]++, xf);
                    if (isTank) _tankEffects?.SyncTank(xf, _fallenYaw[i], false);
                }
            }
            for (int v = 0; v < _variants.Length; v++) _variants[v].VisibleInstanceCount = _visibleCounts[v];
        }
        if (sampleHeights)
        {
            _lastHeightPos = _visualPos;
            _lastHeightYaw = yaw;
            _heightsDirty = false;
        }
        for (int i = alive; i < _attachments.Count; i++) _attachments[i].Visible = false;

        _selectionRing.Visible = Squad.IsAlive && selected;
        _selectionRing.Position = center;
        if (!UseWorldLabels)
        {
            if (_banner is not null) _banner.Visible = false;
            if (_bars is not null) _bars.Visible = false;
            return;
        }
        EnsureWorldLabels();
        _banner!.Visible = Squad.IsAlive;
        float bannerY = Squad.Def.VisualTag == "ah_golem" ? 4.65f : 3.25f;
        _banner.Position = center + new Vector3(0f, bannerY, 0f);
        string state = Squad.IsRouted ? " [ROUTED]"
            : Squad.Def.Has(UnitTrait.Artillery) && !string.IsNullOrEmpty(Squad.ArtilleryStatusTag) ? $" {Squad.ArtilleryStatusTag}"
            : Squad.CurrentCover == CoverState.Trench ? " [IN TRENCH]"
            : Squad.CurrentCover == CoverState.Crater ? " [CRATER]"
            : "";
        string status = "";
        if (Squad.IsPinned) status += " [PINNED]";
        if (Squad.AegisTimer > 0f) status += " [AEGIS]";
        if (Squad.CorrodedTimer > 0f) status += " [CORRODED]";
        if (Squad.HexSurgeTimer > 0f) status += " [HEX]";
        if (Squad.BlindedTimer > 0f) status += " [BLIND]";
        string nextBanner = $"{Squad.Def.Name} ({alive}/{Squad.Def.ModelCount}){state}{status}";
        if (nextBanner != _lastBannerText)
        {
            _lastBannerText = nextBanner;
            _banner.Text = nextBanner;
        }
        _bars!.UpdateState(center + new Vector3(0f, bannerY - 0.36f, 0f), Squad);
    }

    private void SyncRigged(float dt, int alive, float yaw, Basis baseRot, bool marching, float speedRatio, float supp, bool sampleHeights)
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
            string? clip = DriveRiggedAnimation(i, _riggedAnimPlayers[i], animState, speedRatio);

            if (i < alive)
            {
                Vector3 offset = baseRot * new Vector3(_interpSlotX[i], 0f, _interpSlotZ[i]);
                float wx = _visualPos.X + offset.X;
                float wz = _visualPos.Y + offset.Z;
                float wy = sampleHeights ? (_slotY[i] = TerrainTextures.SampleHeight(wx, wz)) : _slotY[i];
                var rot = Basis.FromEuler(new Vector3(0f, yaw + s.Yaw, 0f)).Scaled(Vector3.One * s.HeightScale);
                var xf = new Transform3D(rot, new Vector3(wx, wy, wz));
                node.Transform = xf;

                if (i < _attachments.Count)
                {
                    _attachments[i].Visible = true;
                    _attachments[i].GlobalTransform = new Transform3D(rot.Orthonormalized(), xf * UnitAttachments.LocalOffset(Squad.Def));
                }
            }
            else if (!_fallenSettled[i])
            {
                _fallAnim[i] = Math.Min(1f, _fallAnim[i] + dt * 3.2f);
                Transform3D xf;
                if (clip is not null)
                {
                    xf = new Transform3D(Basis.FromEuler(new Vector3(0f, _fallenYaw[i], 0f)).Scaled(Vector3.One * s.HeightScale), _fallenPos[i]);
                    _fallenFinalXf[i] = xf;
                    _fallenSettled[i] = true;
                }
                else
                {
                    float a = _fallAnim[i];
                    var rot = Basis.FromEuler(new Vector3(a * a * 1.48f, _fallenYaw[i], 0.25f * a)).Scaled(Vector3.One * s.HeightScale);
                    xf = new Transform3D(rot, _fallenPos[i] + new Vector3(0f, 0.12f * (1f - a) + 0.08f, 0f));
                    if (a >= 1f)
                    {
                        _fallenFinalXf[i] = xf;
                        _fallenSettled[i] = true;
                    }
                }
                node.Transform = xf;
            }
        }
    }

    private string? DriveRiggedAnimation(int slotIndex, AnimationPlayer? ap, UnitAnimState state, float speedRatio)
    {
        if (ap is null) return null;
        string? clip = UnitAnimationMap.ResolveClip(ap.GetAnimationList(), state);
        if (clip is null) return null;
        ap.SpeedScale = state == UnitAnimState.Walk ? Math.Clamp(speedRatio, 0.35f, 1.6f) : 1f;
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
