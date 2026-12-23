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
    private readonly BattleSim _sim;
    private readonly SoldierMotion _motion;
    private SquadSoldiers _soldiers = null!;
    private bool _isAnimatedInfantry;
    private bool _isMounted; // riders move one by one too, but the leg shader is made for men on foot
    private MarkIvTankEffects? _tankEffects;
    private HeavyUnitMotion? _heavy;
    private GolemRig? _golemRig;
    private float _crewYaw;
    private bool _crewYawInit;

    /// <summary>Called on each golem footfall with the foot position and stride strength (0..1).</summary>
    public Action<Vector3, float>? Footfall;
    private float _prevTotalHp;
    private MultiMesh[] _variants = Array.Empty<MultiMesh>();
    private bool _isRigged;
    private bool _isSkinned; // motion-captured human model (SkinnedSoldiers)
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
    private int[] _soldierVariant = Array.Empty<int>();
    private int[] _variantInstanceIdx = Array.Empty<int>();
    private bool[] _hiddenWritten = Array.Empty<bool>();
    private Vector3[] _soldierWorldPos = Array.Empty<Vector3>();
    private int _shadowStart = -1;
    private bool[] _shadowVisible = Array.Empty<bool>();
    private SoldierMotionFeedback _feedback = null!;

    public RegimentView(
        SquadState squad,
        BattleSim sim,
        SoldierMotion motion,
        Action<Vector3>? onCasualty = null,
        UnitGroundShadowPool? shadowPool = null)
    {
        Squad = squad;
        _onCasualty = onCasualty;
        _shadowPool = shadowPool;
        _sim = sim;
        _motion = motion;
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
        if (def.ModelCount == 1)
        {
            // FormationLayout puts a lone model half a file off-centre; a heavy unit stands on its squad's spot.
            _openSlots[0] = _openSlots[0] with { X = 0f, Z = 0f };
            if (_trenchSlots.Length > 0) _trenchSlots[0] = _trenchSlots[0] with { X = 0f, Z = 0f };
        }
        SpaceOutGuns(def);
        _slots = _openSlots;
        if (def.VisualTag is "gb_tank" or "ah_golem")
        {
            _heavy = new HeavyUnitMotion(golem: def.VisualTag == "ah_golem");
            _heavy.OnFootfall = (p, s) => Footfall?.Invoke(p, s);
        }
        _isAnimatedInfantry = SquadSoldiers.MovesAsMen(def);
        _isMounted = def.Has(UnitTrait.Cavalry);
        if (_isAnimatedInfantry)
        {
            _soldiers = new SquadSoldiers(_sim, Squad, TerrainTextures.SampleHeight, variantCount);
            _motion.Add(_soldiers);
        }
        _fallen = new bool[_slots.Length];
        _fallAnim = new float[_slots.Length];
        _fallenPos = new Vector3[_slots.Length];
        _fallenYaw = new float[_slots.Length];
        _fallenFinalXf = new Transform3D[_slots.Length];
        _fallenSettled = new bool[_slots.Length];
        _hiddenWritten = new bool[_slots.Length];
        _soldierWorldPos = new Vector3[_slots.Length];
        _soldierVariant = new int[_slots.Length];
        _variantInstanceIdx = new int[_slots.Length];
        _shadowVisible = new bool[_slots.Length];
        _feedback = new SoldierMotionFeedback(Squad.Id, _slots.Length);
        _shadowStart = _shadowPool?.AllocateBlock(_slots.Length) ?? -1;
        _prevAlive = Math.Min(Squad.AliveModels, _slots.Length);

        _isRigged = UnitAssetLoader.IsRiggedScene(def);
        _isSkinned = !_isRigged && _isAnimatedInfantry && SkinnedSoldiers.Has(def);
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
            int models = _isSkinned ? SkinnedSoldiers.Faces + 1 : variantCount; // the last model has empty hands, for gunners
            var perVariant = new int[models];
            for (int i = 0; i < _slots.Length; i++)
            {
                int v = _isSkinned ? (IsGunner(i) ? SkinnedSoldiers.Faces : SkinnedSoldiers.FaceOf(seed, i)) : _openSlots[i].Variant;
                _soldierVariant[i] = v;
                _variantInstanceIdx[i] = perVariant[v]++;
            }

            _variants = new MultiMesh[models];
            for (int v = 0; v < models; v++)
            {
                if (perVariant[v] == 0 || _guns is not null) continue;
                // The golem's limbs are separate hinged pieces (GolemRig); its MultiMesh draws only the body.
                var baseMesh = _isSkinned ? (v == SkinnedSoldiers.Faces ? SkinnedSoldiers.CrewMeshFor(def, 0) : SkinnedSoldiers.MeshFor(def, v))! : def.VisualTag == "ah_golem" ? GolemRig.BodyMesh : def.VisualTag == "gb_tank" && MachineModels.Piece("markiv", "hull") is { } hull ? hull : UnitAssetLoader.GetUnitMesh(def, v);
                var mesh = !_isSkinned && _isAnimatedInfantry && !_isMounted ? UnitMaterials.AnimatedInfantryMesh(baseMesh, def.Has(UnitTrait.Armored)) : baseMesh;
                _variants[v] = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseCustomData = _isAnimatedInfantry,
                    Mesh = mesh,
                    InstanceCount = perVariant[v],
                    VisibleInstanceCount = -1,
                };
                var men = new MultiMeshInstance3D { Multimesh = _variants[v], Layers = 2 }; // decals (cull mask 1) skip soldiers
                AddChild(men);
                if (!_isSkinned) continue;
                // The same men once more, for the sun only: a shadow on mud needs far less detail than the man.
                men.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                AddChild(new MultiMeshInstance3D { Multimesh = _variants[v], Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, LodBias = 0.25f });
            }
        }

        if (UnitAttachments.Has(def))
            for (int i = 0; i < def.ModelCount; i++)
            {
                var a = UnitAttachments.Create(def);
                _attachments.Add(a);
                AddChild(a);
            }

        if (def.VisualTag == "ah_golem")
        {
            _golemRig = new GolemRig { Name = "GolemRig" };
            AddChild(_golemRig);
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
        Sync(selected: false, simDt: 0f, battleTime: 0f, interpAlpha: 1f);
    }

    /// <summary>
    /// Picks distinct alive soldiers to fire, triggers their individual recoil animation, and appends
    /// their world-space muzzle positions to <paramref name="outMuzzles"/>.
    /// </summary>
    public int PickFiringMuzzles(int count, List<Vector3> outMuzzles)
    {
        outMuzzles.Clear();
        int alive = Math.Min(Squad.AliveModels, _slots.Length);
        if (alive <= 0 || count <= 0) return 0;

        int req = Math.Min(count, 8);
        Span<int> indices = stackalloc int[req];
        bool isArtillery = Squad.Def.Has(UnitTrait.Artillery) || Squad.Def.Has(UnitTrait.Indirect);
        float muzzleY = _guns?.Muzzle.Y ?? (isArtillery ? 1.15f : 1.28f);
        float fwdOff = _guns?.Muzzle.Z ?? (isArtillery ? 0.45f : _isSkinned ? 1.15f : 0.55f);
        float duration = isArtillery ? 0.30f : 0.19f;

        if (_isAnimatedInfantry && !_isRigged)
        {
            Span<int> aliveMap = stackalloc int[_slots.Length];
            int aliveLen = 0;
            for (int i = 0; i < _slots.Length; i++)
                if (_soldiers.Locomotion.Soldiers[i].Alive) aliveMap[aliveLen++] = i;
            if (aliveLen == 0) return 0;

            int pickedAnim = _feedback.PickFiringIndices(aliveLen, req, indices);
            for (int k = 0; k < pickedAnim; k++)
            {
                int idx = aliveMap[indices[k]];
                _feedback.TriggerRecoil(idx, duration);
                float h = _soldiers.Locomotion.Soldiers[idx].Heading;
                var solFwd = new Vector3(MathF.Sin(h), 0f, MathF.Cos(h));
                float muzzle = _isSkinned ? SkinnedSoldiers.MuzzleHeight(_soldiers.Locomotion.Soldiers[idx].DownWeight) : muzzleY;
                outMuzzles.Add(_soldierWorldPos[idx] + solFwd * fwdOff + new Vector3(0f, muzzle, 0f));
            }
            return pickedAnim;
        }

        int picked = _feedback.PickFiringIndices(alive, req, indices);
        var fwd = new Vector3(MathF.Sin(_visualYaw), 0f, MathF.Cos(_visualYaw));

        for (int k = 0; k < picked; k++)
        {
            int idx = indices[k];
            _feedback.TriggerRecoil(idx, duration);
            outMuzzles.Add(_soldierWorldPos[idx] + fwd * fwdOff + new Vector3(0f, muzzleY, 0f));
        }
        return picked;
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

    public void Sync(bool selected, float simDt = 0f, float battleTime = 0f, float interpAlpha = 1f)
    {
        float dt = Math.Max(0f, simDt);
        float t = battleTime;
        float alpha = Math.Clamp(interpAlpha, 0f, 1f);

        // March detection with a short hold so soldiers do not flicker between stride and idle.
        float moved = Squad.Position.DistanceTo(_lastPos);
        if (dt > 0f)
        {
            if (moved > 0.0005f || Squad.CurrentSpeed > 0.12f) _marchHold = 0.22f;
            else _marchHold = Math.Max(0f, _marchHold - dt);
            _lastPos = Squad.Position;
        }

        float groundSpeed = Squad.CurrentSpeed > 0.001f
            ? Squad.CurrentSpeed
            : (Squad.Position.DistanceTo(Squad.PrevPosition) / BattleClock.FixedTick);
        bool isTank = Squad.Def.VisualTag == "gb_tank";
        bool isArtillery = Squad.Def.Has(UnitTrait.Artillery);
        bool isGolem = Squad.Def.VisualTag == "ah_golem";
        bool isVehicle = isArtillery || isTank;
        float speedRatio = (Squad.IsInTrench || isVehicle)
            ? 0f
            : Math.Clamp(groundSpeed / Math.Max(1f, Squad.Def.Speed), 0f, 1.5f);
        bool marching = (_marchHold > 0f || speedRatio > 0.08f) && !Squad.IsInTrench;
        if (dt > 0f) _walkPhase += groundSpeed * dt * 2.2f;

        float supp = Math.Clamp(Squad.Suppression / 100f, 0f, 1f);
        if (Squad.Def.Has(UnitTrait.Unbreakable)) supp = 0f; // golems and revenants do not cower

        _visualPos = new Vector2(
            Mathf.Lerp(Squad.PrevPosition.X, Squad.Position.X, alpha),
            Mathf.Lerp(Squad.PrevPosition.Z, Squad.Position.Z, alpha));
        float prevYaw = Mathf.Atan2(Squad.PrevFacing.X, Squad.PrevFacing.Z);
        float currYaw = Mathf.Atan2(Squad.Facing.X, Squad.Facing.Z);
        _visualYaw = Mathf.LerpAngle(prevYaw, currYaw, alpha);
        float yaw = _visualYaw;
        if (isArtillery)
        {
            // A gun crew stands in a line several metres wide; turning it at the simulation's rate swings the end men
            // round faster than a man can run, so the drawn line wheels at a walking pace instead.
            if (!_crewYawInit) { _crewYaw = yaw; _crewYawInit = true; }
            else if (dt > 0f)
            {
                float err = Mathf.Wrap(yaw - _crewYaw, -Mathf.Pi, Mathf.Pi);
                float stepYaw = err * (1f - MathF.Exp(-5f * dt));
                _crewYaw = Mathf.Wrap(_crewYaw + Math.Clamp(stepYaw, -0.45f * dt, 0.45f * dt), -Mathf.Pi, Mathf.Pi);
            }
            yaw = _crewYaw;
        }
        var baseRot = Basis.FromEuler(new Vector3(0f, yaw, 0f));

        int alive = Math.Min(Squad.AliveModels, _slots.Length);
        if (!(_isAnimatedInfantry && !_isRigged))
        {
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
                    _hiddenWritten[i] = false;
                    _fallenPos[i] = new Vector3(wx, wy, wz);
                    _fallenYaw[i] = yaw + s.Yaw;
                    _onCasualty?.Invoke(new Vector3(wx, wy + 0.55f, wz));
                    if (_shadowStart >= 0 && _shadowVisible[i])
                    {
                        _shadowPool?.HideShadow(_shadowStart + i);
                        _shadowVisible[i] = false;
                    }
                }
            }
            else if (alive > _prevAlive)
            {
                for (int i = _prevAlive; i < alive; i++)
                {
                    _fallen[i] = false;
                    _fallenSettled[i] = false;
                    _hiddenWritten[i] = false;
                }
                _heightsDirty = true;
            }
        }
        _prevAlive = alive;

        _slots = (Squad.CurrentCover == CoverState.Trench && !Squad.Def.Has(UnitTrait.Armored) && !Squad.Def.Has(UnitTrait.Artillery))
            ? _trenchSlots
            : _openSlots;
        bool slotsTransitioning = false;
        if (dt > 0f)
        {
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
        }

        bool posMoved = _heightsDirty || (_visualPos - _lastHeightPos).LengthSquared() > 1e-6f;
        bool yawChanged = _heightsDirty || MathF.Abs(yaw - _lastHeightYaw) > 1e-4f;
        bool sampleHeights = _heightsDirty || posMoved || yawChanged || slotsTransitioning;
        if (posMoved) _centerY = TerrainTextures.SampleHeight(_visualPos.X, _visualPos.Y);
        var center = new Vector3(_visualPos.X, _centerY, _visualPos.Y);

        if (Squad.TotalHp < _prevTotalHp - 0.1f)
        {
            float hpLostFrac = (_prevTotalHp - Squad.TotalHp) / Math.Max(1f, Squad.Def.TotalHp);
            _feedback.TriggerDamageFlinches(alive, hpLostFrac);
        }
        _prevTotalHp = Squad.TotalHp;
        _feedback.UpdateMeleeCadence(dt, Squad.FireFlashTimer > 0f && Squad.LastFireWasMelee, alive);
        if (_isSkinned) _feedback.UpdateStabs(dt, Squad.FireFlashTimer > 0f && Squad.LastFireWasMelee);
        _feedback.Step(dt);

        if (_isAnimatedInfantry && !_isRigged)
        {
            SyncAnimatedInfantry(dt, t, alpha, speedRatio);
        }
        else if (_guns is not null)
        {
            SyncGuns(dt, alive, yaw, groundSpeed, baseRot, sampleHeights);
        }
        else if (_isRigged)
        {
            SyncRigged(dt, alive, yaw, baseRot, marching, speedRatio, supp, sampleHeights);
        }
        else
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                ref readonly var s = ref _slots[i];
                int v = _soldierVariant[i];
                int instIdx = _variantInstanceIdx[i];

                if (i < alive)
                {
                    _hiddenWritten[i] = false;
                    Vector3 offset = baseRot * new Vector3(_interpSlotX[i], 0f, _interpSlotZ[i]);
                    float wx = _visualPos.X + offset.X;
                    float wz = _visualPos.Y + offset.Z;
                    float wy = sampleHeights ? (_slotY[i] = TerrainTextures.SampleHeight(wx, wz)) : _slotY[i];
                    _soldierWorldPos[i] = new Vector3(wx, wy, wz);

                    Transform3D xf;
                    if (_heavy is not null && i == 0)
                    {
                        xf = _heavy.Step(Squad, new Vector2(wx, wz), yaw, dt, t);
                        if (isGolem) xf.Basis = xf.Basis.Scaled(new Vector3(s.HeightScale, s.HeightScale, s.HeightScale));
                        _golemRig?.Sync(xf, _heavy.Pose);
                        _soldierWorldPos[i] = new Vector3(xf.Origin.X, wy, xf.Origin.Z);
                        if (isTank) _tankEffects?.SyncTank(xf, _heavy.Yaw, Squad.IsAlive, _heavy.TrackTravel, _heavy.Speed);
                        if (_shadowStart >= 0)
                        {
                            if (isTank) _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 2.0f, 2.75f, _heavy.Yaw, 0.84f);
                            else _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 1.35f, 1.35f, _heavy.Yaw, 0.80f);
                            _shadowVisible[i] = true;
                        }
                    }
                    else if (isTank)
                    {
                        var (tPitch, tRoll) = MarkIvTankVisuals.ComputeTerrainPitchRoll(wx, wz, yaw);
                        var tRot = Basis.FromEuler(new Vector3(tPitch, yaw, tRoll));
                        xf = new Transform3D(tRot, new Vector3(wx, wy, wz));
                        _tankEffects?.SyncTank(xf, yaw, Squad.IsAlive);
                        if (_shadowStart >= 0)
                        {
                            _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 2.0f, 2.75f, yaw, 0.84f);
                            _shadowVisible[i] = true;
                        }
                    }
                    else
                    {
                        float recoil01 = _feedback.GetRecoil01(i);
                        float flinch01 = _feedback.GetFlinch01(i);
                        var (bob, roll, pitch, breath) = FormationLayout.Animate(
                            s, t, _walkPhase, speedRatio, supp,
                            inTrench: Squad.CurrentCover == CoverState.Trench && !isArtillery && !isGolem,
                            fireRecoil01: isArtillery ? recoil01 * 0.5f : recoil01,
                            hitFlinch01: isGolem ? flinch01 * 0.25f : flinch01);
                        var rot = Basis.FromEuler(new Vector3(pitch + s.LeanZ, yaw + s.Yaw, roll + s.LeanX))
                            .Scaled(new Vector3(s.HeightScale, s.HeightScale * breath, s.HeightScale));
                        xf = new Transform3D(rot, new Vector3(wx, wy + bob, wz));

                        if (_shadowStart >= 0)
                        {
                            if (isGolem) _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 1.35f, 1.35f, yaw, 0.80f);
                            else if (isArtillery) _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 1.25f, 1.45f, yaw, 0.72f);
                            else _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 0.48f, 0.48f, yaw, 0.66f);
                            _shadowVisible[i] = true;
                        }
                    }
                    _variants[v].SetInstanceTransform(instIdx, xf);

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
                        if (dt > 0f) _fallAnim[i] = Math.Min(1f, _fallAnim[i] + dt * 3.2f);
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
                    _variants[v].SetInstanceTransform(instIdx, xf);
                    if (isGolem) _golemRig?.Sync(xf, GolemPose.Rest);
                    if (isTank) _tankEffects?.SyncTank(xf, _fallenYaw[i], false);
                    if (_shadowStart >= 0 && _shadowVisible[i])
                    {
                        _shadowPool?.HideShadow(_shadowStart + i);
                        _shadowVisible[i] = false;
                    }
                }
                else
                {
                    if (!_hiddenWritten[i])
                    {
                        _variants[v].SetInstanceTransform(instIdx, new Transform3D(Basis.FromScale(Vector3.Zero), Vector3.Zero));
                        _hiddenWritten[i] = true;
                        if (_golemRig is not null) _golemRig.Visible = false;
                    }
                    if (_shadowStart >= 0 && _shadowVisible[i])
                    {
                        _shadowPool?.HideShadow(_shadowStart + i);
                        _shadowVisible[i] = false;
                    }
                }
            }
        }
        if (sampleHeights)
        {
            _lastHeightPos = _visualPos;
            _lastHeightYaw = yaw;
            _heightsDirty = false;
        }
        if (!(_isAnimatedInfantry && !_isRigged))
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
            : Squad.CurrentCover is CoverState.Pillbox or CoverState.BreachedPillbox ? " [IN PILLBOX]"
            : Squad.CurrentCover == CoverState.Trench ? " [IN TRENCH]"
            : Squad.CurrentCover == CoverState.Crater ? " [CRATER]"
            : "";
        string status = "";
        if (Squad.IsPinned) status += " [PINNED]";
        if (Squad.AegisTimer > 0f) status += " [AEGIS]";
        if (Squad.CorrodedTimer > 0f) status += " [CORRODED]";
        if (Squad.HexSurgeTimer > 0f) status += " [HEX]";
        if (Squad.BlindedTimer > 0f) status += " [BLIND]";
        string nextBanner = $"{Squad.Name} ({alive}/{Squad.FullStrength}){state}{status}";
        if (nextBanner != _lastBannerText)
        {
            _lastBannerText = nextBanner;
            _banner.Text = nextBanner;
        }
        _bars!.UpdateState(center + new Vector3(0f, bannerY - 0.36f, 0f), Squad);
    }

    private void SyncAnimatedInfantry(float dt, float t, float alpha, float speedRatio)
    {
        // Casualties picked by SoldierLocomotion keep their permanent MultiMesh & shadow indices.
        foreach (int idx in _soldiers.Died)
        {
            ref readonly var sol = ref _soldiers.Locomotion.Soldiers[idx];
            if (sol.Alive) continue;
            float wy = sol.HasInitializedY ? sol.VisualY : TerrainTextures.SampleHeight(sol.WorldX, sol.WorldZ);
            _fallen[idx] = Squad.BuriedTimer <= 0f; // the dead of a collapsed pillbox lie under it
            _fallAnim[idx] = _isSkinned ? SkinnedSoldiers.FallStart(sol.DownWeight) : 0f;
            _fallenSettled[idx] = false;
            _hiddenWritten[idx] = false;
            _fallenPos[idx] = new Vector3(sol.WorldX, wy, sol.WorldZ);
            _fallenYaw[idx] = sol.Heading;
            if (_isMounted) _fallenPos[idx] = _soldierWorldPos[idx];
            if (_fallen[idx]) _onCasualty?.Invoke(new Vector3(sol.WorldX, wy + 0.55f, sol.WorldZ));
            if (_shadowStart >= 0 && _shadowVisible[idx])
            {
                _shadowPool?.HideShadow(_shadowStart + idx);
                _shadowVisible[idx] = false;
            }
        }
        foreach (int idx in _soldiers.Revived)
        {
            if (!_soldiers.Locomotion.Soldiers[idx].Alive) continue;
            _fallen[idx] = false;
            _fallenSettled[idx] = false;
            _hiddenWritten[idx] = false;
        }
        _soldiers.Died.Clear();
        _soldiers.Revived.Clear();

        for (int i = 0; i < _slots.Length; i++)
        {
            ref readonly var s = ref _slots[i];
            ref readonly var sol = ref _soldiers.Locomotion.Soldiers[i];
            int v = _soldierVariant[i];
            int instIdx = _variantInstanceIdx[i];

            bool buried = sol.Alive && !_soldiers.IsInSight(i);
            if (sol.Alive && !buried)
            {
                _hiddenWritten[i] = false;
                var pose = _soldiers.PoseOf(i, alpha);
                _soldierWorldPos[i] = new Vector3(pose.X, pose.Y, pose.Z);
                if (_isMounted && _isSkinned) pose = Ride(i, pose, sol.Speed, dt);
                float recoil01 = _feedback.GetRecoil01(i);
                float flinch01 = _feedback.GetFlinch01(i);
                float kickPitch = recoil01 > 0.001f ? -0.18f * MathF.Sin(recoil01 * MathF.PI) : 0f;
                float flinchRoll = flinch01 > 0.001f ? 0.18f * MathF.Sin(flinch01 * MathF.PI) * (s.IdlePhase > MathF.PI ? 1f : -1f) : 0f;
                float flinchPitch = flinch01 > 0.001f ? -0.12f * MathF.Sin(flinch01 * MathF.PI) : 0f;
                float breath = 1f + 0.005f * MathF.Sin(s.IdlePhase + t * s.IdleRate * 1.7f);

                float bob = 0f;
                if (_isMounted && !_isSkinned)
                {
                    var ride = FormationLayout.Animate(s, t, _walkPhase, speedRatio, 0f);
                    bob = ride.Bob;
                    flinchRoll += ride.Roll;
                    flinchPitch += ride.Pitch;
                }

                var rot = Basis.FromEuler(new Vector3(kickPitch + flinchPitch + s.LeanZ, pose.Heading, flinchRoll + s.LeanX))
                    .Scaled(new Vector3(s.HeightScale, s.HeightScale * breath, s.HeightScale));
                if (_isSkinned) rot = Basis.FromEuler(new Vector3(0f, pose.Heading, 0f)).Scaled(Vector3.One * s.HeightScale); // the shader moves him
                var xf = new Transform3D(rot, _soldierWorldPos[i] + new Vector3(0f, bob, 0f));
                _variants[v].SetInstanceTransform(instIdx, xf);
                _variants[v].SetInstanceCustomData(instIdx, _isSkinned
                    ? PoseOfMan(i, pose, sol, recoil01, flinch01, dt)
                    : new Color(Mathf.PosMod(pose.StridePhase, Mathf.Tau), pose.StepLength, MathF.Max(sol.CrouchWeight, MathF.Min(sol.DownWeight, 1f)), sol.AimWeight));

                if (_shadowStart >= 0)
                {
                    _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 0.48f, 0.48f, pose.Heading, 0.66f);
                    _shadowVisible[i] = true;
                }
                if (i < _attachments.Count)
                {
                    _attachments[i].Visible = true;
                    _attachments[i].GlobalTransform = new Transform3D(xf.Basis.Orthonormalized(), xf * UnitAttachments.LocalOffset(Squad.Def));
                }
            }
            else if (_fallen[i] && !buried)
            {
                Transform3D xf;
                if (_fallenSettled[i])
                {
                    xf = _fallenFinalXf[i];
                }
                else
                {
                    if (dt > 0f) _fallAnim[i] = Math.Min(1f, _fallAnim[i] + dt * (_isSkinned ? 0.42f : 3.2f));
                    float a = _fallAnim[i];
                    var rot = Basis.FromEuler(new Vector3(a * a * 1.48f, _fallenYaw[i], 0.25f * a))
                        .Scaled(new Vector3(s.HeightScale, s.HeightScale, s.HeightScale));
                    xf = _isSkinned ? SkinnedSoldiers.FallenTransform(_fallenPos[i], _fallenYaw[i], s.HeightScale, a) : new Transform3D(rot, _fallenPos[i] + new Vector3(0f, 0.12f * (1f - a) + 0.08f, 0f));
                    if (a >= 1f) { _fallenFinalXf[i] = xf; _fallenSettled[i] = true; }
                }
                _variants[v].SetInstanceTransform(instIdx, xf);
                _variants[v].SetInstanceCustomData(instIdx, _isSkinned ? SkinnedSoldiers.DeathPose(i * 7 + _shadowStart, _fallAnim[i], sol.DownWeight) : new Color(0f, 0f, 0f, 0f));
                if (i < _attachments.Count) _attachments[i].Visible = false;
                if (_shadowStart >= 0 && _shadowVisible[i])
                {
                    _shadowPool?.HideShadow(_shadowStart + i);
                    _shadowVisible[i] = false;
                }
            }
            else if (!_hiddenWritten[i])
            {
                _variants[v].SetInstanceTransform(instIdx, new Transform3D(Basis.FromScale(Vector3.Zero), Vector3.Zero));
                _variants[v].SetInstanceCustomData(instIdx, new Color(0f, 0f, 0f, 0f));
                if (i < _attachments.Count) _attachments[i].Visible = false;
                if (_shadowStart >= 0 && _shadowVisible[i])
                {
                    _shadowPool?.HideShadow(_shadowStart + i);
                    _shadowVisible[i] = false;
                }
                _hiddenWritten[i] = true;
            }
        }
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
            string? clip = DriveRiggedAnimation(i, _riggedAnimPlayers[i], animState, speedRatio, paused: dt <= 0f);

            if (i < alive)
            {
                Vector3 offset = baseRot * new Vector3(_interpSlotX[i], 0f, _interpSlotZ[i]);
                float wx = _visualPos.X + offset.X;
                float wz = _visualPos.Y + offset.Z;
                float wy = sampleHeights ? (_slotY[i] = TerrainTextures.SampleHeight(wx, wz)) : _slotY[i];
                _soldierWorldPos[i] = new Vector3(wx, wy, wz);
                var rot = Basis.FromEuler(new Vector3(0f, yaw + s.Yaw, 0f)).Scaled(Vector3.One * s.HeightScale);
                var xf = new Transform3D(rot, new Vector3(wx, wy, wz));
                node.Transform = xf;

                if (_shadowStart >= 0)
                {
                    _shadowPool?.SetShadow(_shadowStart + i, _soldierWorldPos[i], 0.48f, 0.48f, yaw, 0.66f);
                    _shadowVisible[i] = true;
                }

                if (i < _attachments.Count)
                {
                    _attachments[i].Visible = true;
                    _attachments[i].GlobalTransform = new Transform3D(rot.Orthonormalized(), xf * UnitAttachments.LocalOffset(Squad.Def));
                }
            }
            else if (!_fallenSettled[i])
            {
                if (dt > 0f) _fallAnim[i] = Math.Min(1f, _fallAnim[i] + dt * 3.2f);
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
                if (_shadowStart >= 0 && _shadowVisible[i])
                {
                    _shadowPool?.HideShadow(_shadowStart + i);
                    _shadowVisible[i] = false;
                }
            }
        }
    }

    private string? DriveRiggedAnimation(int slotIndex, AnimationPlayer? ap, UnitAnimState state, float speedRatio, bool paused)
    {
        if (ap is null) return null;
        string? clip = UnitAnimationMap.ResolveClip(ap.GetAnimationList(), state);
        if (clip is null) return null;
        ap.SpeedScale = paused ? 0f : (state == UnitAnimState.Walk ? Math.Clamp(speedRatio, 0.35f, 1.6f) : 1f);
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
