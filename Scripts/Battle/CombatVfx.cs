using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Pooled MultiMesh combat VFX: slender ballistic tracers, directional muzzle flashes
/// with pooled OmniLight3D flickers and gunsmoke wisps, and multi-stage artillery explosions
/// (HDR core flash, orange light, dirt clod plume, lingering smoke wisps, crater decal hook).
/// </summary>
public partial class CombatVfx : Node3D
{
    private const int FlashPoolSize = 64;
    private const int TracerPoolSize = 128;
    private const int ShellPoolSize = 64;
    private const int MudPoolSize = 192;
    private const int SmokePoolSize = 96;

    private struct FlashItem { public Vector3 Pos, Dir; public float Age, Life, StartScale, EndScale; public bool Directional; }
    private struct TracerItem { public Vector3 Start, End; public float Age, Life; }
    private struct ShellItem { public Vector3 Start, End; public float Age, Life, ArcHeight, CraterRadius; public bool IsSmoke; }
    private struct MudItem { public Vector3 Pos, Vel; public float Age, Life, Scale; }
    private struct SmokeItem { public Vector3 Pos, Vel; public float Age, Life, StartScale, EndScale; }

    private MultiMesh _flashMm = null!;
    private MultiMesh _blastMm = null!;
    private MultiMesh _tracerMm = null!;
    private MultiMesh _shellMm = null!;
    private MultiMesh _mudMm = null!;
    private MultiMesh _smokeMm = null!;

    private readonly FlashItem[] _flashes = new FlashItem[FlashPoolSize];
    private readonly FlashItem[] _blasts = new FlashItem[24];
    private readonly TracerItem[] _tracers = new TracerItem[TracerPoolSize];
    private readonly ShellItem[] _shells = new ShellItem[ShellPoolSize];
    private readonly MudItem[] _muds = new MudItem[MudPoolSize];
    private readonly SmokeItem[] _smokes = new SmokeItem[SmokePoolSize];

    private int _flashCursor, _blastCursor, _tracerCursor, _shellCursor, _mudCursor, _smokeCursor;
    private readonly Dictionary<string, float> _volleyCd = new();
    private readonly List<Vector3> _muzzleBuf = new(8);
    private readonly Random _rng = new(1916);
    private CombatLightPool? _lightPool;
    private Func<string, RegimentView?>? _viewLookup;

    public event Action<Vector3, float>? ShellImpacted;

    public void SetLightPool(CombatLightPool pool) => _lightPool = pool;
    public void SetSquadViewLookup(Func<string, RegimentView?>? lookup) => _viewLookup = lookup;

    public override void _Ready()
    {
        // Directional muzzle flash cone/streak
        _flashMm = MakePool(FlashPoolSize,
            new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.085f, Height = 0.50f, RadialSegments = 10 },
            MakeHdrMat(new Color(1.0f, 0.86f, 0.42f), new Color(1.0f, 0.74f, 0.24f), 4.0f));

        // Hot white-orange explosion core sphere
        _blastMm = MakePool(24,
            new SphereMesh { Radius = 0.36f, Height = 0.72f, RadialSegments = 10, Rings = 5 },
            MakeHdrMat(new Color(1.0f, 0.68f, 0.26f), new Color(1.0f, 0.50f, 0.14f), 4.0f));

        // Fast slender ballistic tracer streak
        _tracerMm = MakePool(TracerPoolSize,
            new BoxMesh { Size = new Vector3(0.016f, 0.016f, 1.7f) },
            MakeHdrMat(new Color(1.0f, 0.94f, 0.65f), new Color(1.0f, 0.86f, 0.42f), 3.4f));

        _shellMm = MakePool(ShellPoolSize,
            new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.14f, Height = 0.95f, RadialSegments = 6 },
            MakeHdrMat(new Color(1.0f, 0.55f, 0.18f), new Color(1.0f, 0.45f, 0.12f), 3.0f));

        _mudMm = MakePool(MudPoolSize,
            ShapeKit.Lump(new Vector3(0.055f, 0.038f, 0.047f), 17, 0.55f, 7, 4), // clods of earth
            new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.15f, 0.11f), Roughness = 0.96f });

        _smokeMm = MakePool(SmokePoolSize,
            new QuadMesh { Size = new Vector2(1.0f, 1.0f) },
            new StandardMaterial3D
            {
                AlbedoTexture = BuildSmokeTexture(),
                AlbedoColor = new Color(0.32f, 0.30f, 0.28f, 0.62f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            });
    }

    private MultiMesh MakePool(int count, Mesh mesh, Material mat)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count, VisibleInstanceCount = 0 };
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return mm;
    }

    private static ImageTexture BuildSmokeTexture()
    {
        var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = (x - 15.5f) / 15.5f;
                float dy = (y - 15.5f) / 15.5f;
                float a = Math.Clamp(1f - MathF.Sqrt(dx * dx + dy * dy), 0f, 1f);
                img.SetPixel(x, y, new Color(0.75f, 0.72f, 0.68f, a * a));
            }
        return ImageTexture.CreateFromImage(img);
    }

    private static Vector3 EvalArc(in ShellItem s, float u)
    {
        var p = s.Start.Lerp(s.End, u);
        p.Y += 4f * s.ArcHeight * u * (1f - u);
        return p;
    }

    private static StandardMaterial3D MakeHdrMat(Color albedo, Color emission, float energy) => new()
    {
        AlbedoColor = albedo,
        EmissionEnabled = true,
        Emission = emission,
        EmissionEnergyMultiplier = energy,
        Roughness = 0.3f,
    };

    public void UpdateFromSim(BattleSim sim, float rawDelta)
    {
        float dt = Math.Min(rawDelta, 0.05f);
        float simScale = sim.SpeedMultiplier <= 0f ? 0f : sim.SpeedMultiplier;

        if (simScale > 0f && !sim.IsFinished)
        {
            foreach (var sq in sim.Squads)
            {
                if (!sq.IsAlive || sq.FireFlashTimer <= 0f || sq.LastFireWasMelee || sq.LastFireTargetId is null)
                    continue;

                var target = sim.GetSquad(sq.LastFireTargetId);
                if (target is null || !target.IsAlive) continue;

                _volleyCd.TryGetValue(sq.Id, out float cd);
                cd -= dt * Math.Max(0.5f, simScale);
                if (cd > 0f) { _volleyCd[sq.Id] = cd; continue; }

                bool isArtillery = sq.Def.Has(UnitTrait.Artillery) || sq.Def.Has(UnitTrait.Indirect);
                bool isMg = sq.Def.Has(UnitTrait.HeavySuppression);

                if (isArtillery)
                {
                    int barrels = Math.Clamp(sq.AliveModels, 1, 2);
                    for (int i = 0; i < barrels; i++) SpawnArtilleryShot(sq, target);
                    _volleyCd[sq.Id] = 1.6f + (float)_rng.NextDouble() * 0.8f;
                }
                else if (isMg)
                {
                    SpawnRangedVolley(sq, target, 2);
                    _volleyCd[sq.Id] = 0.14f;
                }
                else
                {
                    int shots = Math.Clamp(sq.AliveModels / 5, 1, 5);
                    SpawnRangedVolley(sq, target, shots);
                    _volleyCd[sq.Id] = 0.32f + (float)_rng.NextDouble() * 0.23f;
                }
            }
        }

        // Freeze active combat VFX while paused; scale with battle speed otherwise.
        float vfxDt = simScale > 0f ? dt * simScale : 0f;
        if (vfxDt > 0f) StepPools(vfxDt);
    }

    private void SpawnRangedVolley(SquadState atk, SquadState target, int count)
    {
        var right = new Vector3(atk.Facing.Z, 0f, -atk.Facing.X);
        var fwd = new Vector3(atk.Facing.X, 0f, atk.Facing.Z);
        float spread = Math.Min(6f, atk.Def.ModelCount * 0.18f);

        int pickedCount = _viewLookup?.Invoke(atk.Id)?.PickFiringMuzzles(count, _muzzleBuf) ?? 0;
        var muzzle = pickedCount > 0
            ? _muzzleBuf[0]
            : new Vector3(atk.Position.X, TerrainTextures.SampleHeight(atk.Position.X, atk.Position.Z) + 1.25f, atk.Position.Z);
        Audio.AudioManager.PlaySfx3D(
            atk.Def.Has(UnitTrait.HeavySuppression) ? Audio.SoundIds.MgBurst : Audio.SoundIds.RifleVolley,
            muzzle);

        int shots = pickedCount > 0 ? pickedCount : count;
        for (int i = 0; i < shots; i++)
        {
            if (pickedCount > 0)
            {
                muzzle = _muzzleBuf[i];
            }
            else
            {
                float off = ((float)_rng.NextDouble() - 0.5f) * spread;
                float sx = atk.Position.X + right.X * off + fwd.X * 0.65f;
                float sz = atk.Position.Z + right.Z * off + fwd.Z * 0.65f;
                muzzle = new Vector3(sx, TerrainTextures.SampleHeight(sx, sz) + 1.25f, sz);
            }

            float tx = target.Position.X + ((float)_rng.NextDouble() - 0.5f) * 3.8f;
            float tz = target.Position.Z + ((float)_rng.NextDouble() - 0.5f) * 3.8f;
            var end = new Vector3(tx, TerrainTextures.SampleHeight(tx, tz) + 0.85f + (float)_rng.NextDouble() * 0.55f, tz);
            var dir = (end - muzzle).Normalized();

            SpawnDirectionalFlash(muzzle, dir, 0.09f, 1.0f, 0.2f);
            SpawnSmokeWisp(muzzle + dir * 0.25f, dir * 0.8f + Vector3.Up * 0.7f, 0.65f, 0.28f, 0.95f);
            SpawnTracer(muzzle, end, 0.14f + (float)_rng.NextDouble() * 0.08f);
        }
        _lightPool?.SpawnFlash(muzzle, new Color(1.0f, 0.72f, 0.28f), 1.8f, 7.5f, 0.09f);
    }

    private void SpawnArtilleryShot(SquadState atk, SquadState target)
    {
        int pickedCount = _viewLookup?.Invoke(atk.Id)?.PickFiringMuzzles(1, _muzzleBuf) ?? 0;
        Vector3 muzzle;
        if (pickedCount > 0)
        {
            muzzle = _muzzleBuf[0];
        }
        else
        {
            float sx = atk.Position.X + ((float)_rng.NextDouble() - 0.5f) * 3.5f;
            float sz = atk.Position.Z + ((float)_rng.NextDouble() - 0.5f) * 1.5f;
            muzzle = new Vector3(sx, TerrainTextures.SampleHeight(sx, sz) + 1.15f, sz);
        }

        float tx = target.Position.X + ((float)_rng.NextDouble() - 0.5f) * 5.0f;
        float tz = target.Position.Z + ((float)_rng.NextDouble() - 0.5f) * 5.0f;
        var end = new Vector3(tx, TerrainTextures.SampleHeight(tx, tz) + 0.15f, tz);
        var dir = (end - muzzle).Normalized();

        SpawnDirectionalFlash(muzzle, (dir + Vector3.Up * 0.35f).Normalized(), 0.20f, 2.2f, 0.25f);
        SpawnSmokeWisp(muzzle, Vector3.Up * 1.1f + dir * 1.2f, 1.4f, 0.75f, 2.8f);
        _lightPool?.SpawnFlash(muzzle, new Color(1.0f, 0.58f, 0.20f), 3.6f, 12f, 0.18f);
        Audio.AudioManager.PlaySfx3D(Audio.SoundIds.ArtilleryFire, muzzle);

        float dist = muzzle.DistanceTo(end);
        float arcH = Math.Clamp(dist * 0.28f, 5f, 18f);
        float life = Math.Clamp(0.85f + dist * 0.015f, 0.9f, 1.5f);
        _shells[_shellCursor++ % ShellPoolSize] = new ShellItem { Start = muzzle, End = end, Age = 0f, Life = life, ArcHeight = arcH };
    }

    /// <summary>Makes one gun of a battery recoil and returns its muzzle, or null when nothing can be shown.</summary>
    public Vector3? FireOneGun(string batteryId) =>
        _viewLookup?.Invoke(batteryId)?.PickFiringMuzzles(1, _muzzleBuf) > 0 ? _muzzleBuf[0] : null;

    public void SpawnManualArtilleryShell(Vector3 muzzle, Vector3 impact, float craterRadius, bool isSmoke)
    {
        var dir = (impact - muzzle).Normalized();
        SpawnDirectionalFlash(muzzle, (dir + Vector3.Up * 0.35f).Normalized(), 0.20f, 2.2f, 0.25f);
        SpawnSmokeWisp(muzzle, Vector3.Up * 1.1f + dir * 1.2f, 1.4f, 0.75f, 2.8f);
        _lightPool?.SpawnFlash(muzzle, new Color(1.0f, 0.58f, 0.20f), 3.6f, 12f, 0.18f);
        Audio.AudioManager.PlaySfx3D(Audio.SoundIds.ArtilleryFire, muzzle);
        float dist = muzzle.DistanceTo(impact);
        float arcH = Math.Clamp(dist * 0.28f, 5f, 18f);
        float life = Math.Clamp(0.85f + dist * 0.015f, 0.9f, 1.5f);
        _shells[_shellCursor++ % ShellPoolSize] = new ShellItem
        {
            Start = muzzle,
            End = impact,
            Age = 0f,
            Life = life,
            ArcHeight = arcH,
            CraterRadius = craterRadius,
            IsSmoke = isSmoke,
        };
    }

    /// <summary>Multi-stage artillery detonation: HDR core flash, orange light, dirt plume, smoke wisps, crater hook.</summary>
    public void SpawnExplosion(Vector3 pos, float craterRadius = 1.8f)
    {
        _blasts[_blastCursor++ % _blasts.Length] = new FlashItem
        {
            Pos = pos + new Vector3(0f, 0.75f, 0f),
            Age = 0f,
            Life = 0.32f,
            StartScale = 0.85f,
            EndScale = 3.1f,
        };
        _lightPool?.SpawnFlash(pos + new Vector3(0f, 1.8f, 0f), new Color(1.0f, 0.52f, 0.14f), 4.8f, 16f, 0.55f);
        SpawnMudBurst(pos, 16, 1.65f);
        for (int i = 0; i < 6; i++)
        {
            var jitter = new Vector3(((float)_rng.NextDouble() - 0.5f) * 1.4f, 0.4f + (float)_rng.NextDouble() * 0.9f, ((float)_rng.NextDouble() - 0.5f) * 1.4f);
            var vel = new Vector3(((float)_rng.NextDouble() - 0.5f) * 1.2f, 1.6f + (float)_rng.NextDouble() * 2.2f, ((float)_rng.NextDouble() - 0.5f) * 1.2f);
            SpawnSmokeWisp(pos + jitter, vel, 2.2f + (float)_rng.NextDouble() * 1.1f, 1.4f, 4.6f);
        }
        Audio.AudioManager.PlaySfx3D(Audio.SoundIds.ArtilleryImpact, pos);
        ShellImpacted?.Invoke(pos, craterRadius);
    }

    /// <summary>Triggers a brief live combat frame (muzzle flashes, tracers, smoke, multi-stage explosion) for capture verification.</summary>
    public void SpawnShowcaseBurst(Vector3 muzzleBase, Vector3 targetBase, Vector3 blastPos)
    {
        for (int i = 0; i < 6; i++)
        {
            float ox = (i - 2.5f) * 1.2f;
            var m = muzzleBase + new Vector3(ox, 0f, 0f);
            var t = targetBase + new Vector3(ox * 1.1f + 2.5f, 0f, 0f);
            var dir = (t - m).Normalized();
            SpawnDirectionalFlash(m, dir, 0.45f, 1.35f, 0.55f);
            SpawnSmokeWisp(m + dir * 0.3f, Vector3.Up * 0.5f + dir * 0.6f, 2.0f, 0.45f, 1.45f);
            var tracerStart = m.Lerp(t, 0.12f + i * 0.11f);
            SpawnTracer(tracerStart, t, 0.65f);
        }
        _lightPool?.SpawnFlash(muzzleBase + new Vector3(0f, 0.4f, 0f), new Color(1.0f, 0.72f, 0.28f), 2.4f, 9f, 0.45f);
        SpawnExplosion(blastPos, 2.2f);
        StepPools(0.05f); // render immediately even when called while paused (VerifyShotsRunner)
    }

    private void SpawnDirectionalFlash(Vector3 pos, Vector3 dir, float life, float startScale, float endScale) =>
        _flashes[_flashCursor++ % FlashPoolSize] = new FlashItem { Pos = pos, Dir = dir, Age = 0f, Life = life, StartScale = startScale, EndScale = endScale, Directional = true };

    private void SpawnTracer(Vector3 start, Vector3 end, float life) =>
        _tracers[_tracerCursor++ % TracerPoolSize] = new TracerItem { Start = start, End = end, Age = 0f, Life = life };

    private void SpawnSmokeWisp(Vector3 pos, Vector3 vel, float life, float startScale, float endScale) =>
        _smokes[_smokeCursor++ % SmokePoolSize] = new SmokeItem { Pos = pos, Vel = vel, Age = 0f, Life = life, StartScale = startScale, EndScale = endScale };

    public void SpawnMudBurst(Vector3 worldPos, int count = 6, float strength = 1f)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float spd = (1.6f + (float)_rng.NextDouble() * 3.4f) * strength;
            var vel = new Vector3(MathF.Cos(ang) * spd, (3.2f + (float)_rng.NextDouble() * 4.5f) * strength, MathF.Sin(ang) * spd);
            _muds[_mudCursor++ % MudPoolSize] = new MudItem
            {
                Pos = worldPos,
                Vel = vel,
                Age = 0f,
                Life = 0.55f + (float)_rng.NextDouble() * 0.40f,
                Scale = (0.7f + (float)_rng.NextDouble() * 0.8f) * strength,
            };
        }
    }

    private void StepPools(float dt)
    {
        // Directional muzzle flashes
        int fVis = 0;
        for (int i = 0; i < FlashPoolSize; i++)
        {
            ref var f = ref _flashes[i];
            if (f.Life <= 0f || f.Age >= f.Life) { f.Life = 0f; continue; }
            f.Age += dt;
            if (f.Age >= f.Life) { f.Life = 0f; continue; }
            float t = f.Age / f.Life;
            float s = Mathf.Lerp(f.StartScale, f.EndScale, t);
            var basis = f.Directional && f.Dir.LengthSquared() > 1e-4f
                ? Basis.LookingAt(f.Dir, Vector3.Up) * Basis.FromEuler(new Vector3(Mathf.Pi * 0.5f, 0f, 0f))
                : Basis.Identity;
            _flashMm.SetInstanceTransform(fVis++, new Transform3D(basis.Scaled(new Vector3(s, s, s)), f.Pos));
        }
        _flashMm.VisibleInstanceCount = fVis;

        // Explosion HDR core flashes
        int bVis = 0;
        for (int i = 0; i < _blasts.Length; i++)
        {
            ref var b = ref _blasts[i];
            if (b.Life <= 0f || b.Age >= b.Life) { b.Life = 0f; continue; }
            b.Age += dt;
            if (b.Age >= b.Life) { b.Life = 0f; continue; }
            float t = b.Age / b.Life;
            float s = Mathf.Lerp(b.StartScale, b.EndScale, t * (2f - t));
            _blastMm.SetInstanceTransform(bVis++, new Transform3D(Basis.Identity.Scaled(new Vector3(s, s * 0.78f, s)), b.Pos + Vector3.Up * t * 0.7f));
        }
        _blastMm.VisibleInstanceCount = bVis;

        // Fast ballistic tracers
        int tVis = 0;
        for (int i = 0; i < TracerPoolSize; i++)
        {
            ref var tr = ref _tracers[i];
            if (tr.Life <= 0f || tr.Age >= tr.Life) { tr.Life = 0f; continue; }
            tr.Age += dt;
            if (tr.Age >= tr.Life) { tr.Life = 0f; continue; }
            var pos = tr.Start.Lerp(tr.End, tr.Age / tr.Life);
            var dir = (tr.End - tr.Start).Normalized();
            var basis = Basis.LookingAt(dir, Vector3.Up);
            _tracerMm.SetInstanceTransform(tVis++, new Transform3D(basis, pos));
        }
        _tracerMm.VisibleInstanceCount = tVis;

        // Artillery shells
        int sVis = 0;
        for (int i = 0; i < ShellPoolSize; i++)
        {
            ref var sh = ref _shells[i];
            if (sh.Life <= 0f) continue;
            float prevT = sh.Age / sh.Life;
            sh.Age += dt;
            float t = sh.Age / sh.Life;
            if (t >= 1f)
            {
                sh.Life = 0f;
                if (!sh.IsSmoke)
                {
                    float cr = sh.CraterRadius > 0.1f ? sh.CraterRadius : (1.45f + (float)_rng.NextDouble() * 0.95f);
                    SpawnExplosion(sh.End, cr);
                }
                continue;
            }
            var pos = EvalArc(in sh, t);
            var prev = EvalArc(in sh, Math.Max(0f, prevT));
            var dir = (pos - prev).LengthSquared() > 1e-6f ? (pos - prev).Normalized() : Vector3.Down;
            var basis = Basis.LookingAt(dir, Vector3.Up) * Basis.FromEuler(new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
            _shellMm.SetInstanceTransform(sVis++, new Transform3D(basis, pos));
        }
        _shellMm.VisibleInstanceCount = sVis;

        // Mud bursts
        int mVis = 0;
        for (int i = 0; i < MudPoolSize; i++)
        {
            ref var m = ref _muds[i];
            if (m.Life <= 0f || m.Age >= m.Life) { m.Life = 0f; continue; }
            m.Age += dt;
            if (m.Age >= m.Life) { m.Life = 0f; continue; }
            m.Vel.Y -= 14f * dt;
            m.Pos += m.Vel * dt;
            float floorY = TerrainTextures.SampleHeight(m.Pos.X, m.Pos.Z) + 0.05f;
            if (m.Pos.Y < floorY) { m.Pos.Y = floorY; m.Vel.Y = 0f; m.Vel.X *= 0.5f; m.Vel.Z *= 0.5f; }
            float s = m.Scale * (1f - 0.5f * (m.Age / m.Life));
            var basis = Basis.FromEuler(new Vector3(m.Age * 5f, m.Age * 3f, 0f)).Scaled(new Vector3(s, s, s));
            _mudMm.SetInstanceTransform(mVis++, new Transform3D(basis, m.Pos));
        }
        _mudMm.VisibleInstanceCount = mVis;

        // Gunsmoke & lingering blast smoke wisps
        int smVis = 0;
        for (int i = 0; i < SmokePoolSize; i++)
        {
            ref var sm = ref _smokes[i];
            if (sm.Life <= 0f || sm.Age >= sm.Life) { sm.Life = 0f; continue; }
            sm.Age += dt;
            if (sm.Age >= sm.Life) { sm.Life = 0f; continue; }
            sm.Pos += sm.Vel * dt;
            sm.Vel *= 1f - Math.Clamp(dt * 1.4f, 0f, 0.5f);
            float t = sm.Age / sm.Life;
            float s = Mathf.Lerp(sm.StartScale, sm.EndScale, t);
            _smokeMm.SetInstanceTransform(smVis++, new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), sm.Pos));
        }
        _smokeMm.VisibleInstanceCount = smVis;
    }
}
