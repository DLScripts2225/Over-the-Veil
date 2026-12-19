using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>Pooled MultiMesh VFX for muzzle flashes, tracers, ballistic artillery shells, explosions, and mud bursts.</summary>
public partial class CombatVfx : Node3D
{
    private const int FlashPoolSize = 64;
    private const int TracerPoolSize = 128;
    private const int ShellPoolSize = 64;
    private const int MudPoolSize = 192;

    private struct FlashItem { public Vector3 Pos; public float Age, Life, StartScale, EndScale; }
    private struct TracerItem { public Vector3 Start, End; public float Age, Life; }
    private struct ShellItem { public Vector3 Start, End; public float Age, Life, ArcHeight, CraterRadius; public bool IsSmoke; }
    private struct MudItem { public Vector3 Pos, Vel; public float Age, Life, Scale; }

    private MultiMesh _flashMm = null!;
    private MultiMesh _tracerMm = null!;
    private MultiMesh _shellMm = null!;
    private MultiMesh _mudMm = null!;

    private readonly FlashItem[] _flashes = new FlashItem[FlashPoolSize];
    private readonly TracerItem[] _tracers = new TracerItem[TracerPoolSize];
    private readonly ShellItem[] _shells = new ShellItem[ShellPoolSize];
    private readonly MudItem[] _muds = new MudItem[MudPoolSize];

    private int _flashCursor, _tracerCursor, _shellCursor, _mudCursor;
    private readonly Dictionary<string, float> _volleyCd = new();
    private readonly Random _rng = new(1916);

    public event Action<Vector3, float>? ShellImpacted;

    public override void _Ready()
    {
        _flashMm = MakePool(FlashPoolSize,
            new SphereMesh { Radius = 0.32f, Height = 0.64f, RadialSegments = 8, Rings = 4 },
            MakeHdrMat(new Color(1.0f, 0.78f, 0.32f), new Color(1.0f, 0.72f, 0.25f), 3.5f));

        _tracerMm = MakePool(TracerPoolSize,
            new BoxMesh { Size = new Vector3(0.055f, 0.055f, 1.45f) },
            MakeHdrMat(new Color(1.0f, 0.90f, 0.55f), new Color(1.0f, 0.82f, 0.38f), 2.6f));

        _shellMm = MakePool(ShellPoolSize,
            new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.14f, Height = 0.95f, RadialSegments = 6 },
            MakeHdrMat(new Color(1.0f, 0.55f, 0.18f), new Color(1.0f, 0.45f, 0.12f), 3.0f));

        _mudMm = MakePool(MudPoolSize,
            new BoxMesh { Size = new Vector3(0.22f, 0.22f, 0.22f) },
            new StandardMaterial3D { AlbedoColor = new Color(0.14f, 0.10f, 0.07f), Roughness = 0.95f });
    }

    private MultiMesh MakePool(int count, Mesh mesh, Material mat)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count, VisibleInstanceCount = 0 };
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return mm;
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

        StepPools(dt * Math.Max(0.25f, simScale == 0f ? 0f : simScale));
    }

    private void SpawnRangedVolley(SquadState atk, SquadState target, int count)
    {
        var right = new Vector3(atk.Facing.Z, 0f, -atk.Facing.X);
        var fwd = new Vector3(atk.Facing.X, 0f, atk.Facing.Z);
        float spread = Math.Min(6f, atk.Def.ModelCount * 0.18f);

        var muzzle = new Vector3(atk.Position.X, TerrainTextures.SampleHeight(atk.Position.X, atk.Position.Z) + 1.25f, atk.Position.Z);
        Audio.AudioManager.PlaySfx3D(
            atk.Def.Has(UnitTrait.HeavySuppression) ? Audio.SoundIds.MgBurst : Audio.SoundIds.RifleVolley,
            muzzle);

        for (int i = 0; i < count; i++)
        {
            float off = ((float)_rng.NextDouble() - 0.5f) * spread;
            float sx = atk.Position.X + right.X * off + fwd.X * 0.6f;
            float sz = atk.Position.Z + right.Z * off + fwd.Z * 0.6f;
            muzzle = new Vector3(sx, TerrainTextures.SampleHeight(sx, sz) + 1.25f, sz);

            float tx = target.Position.X + ((float)_rng.NextDouble() - 0.5f) * 3.8f;
            float tz = target.Position.Z + ((float)_rng.NextDouble() - 0.5f) * 3.8f;
            var end = new Vector3(tx, TerrainTextures.SampleHeight(tx, tz) + 0.8f + (float)_rng.NextDouble() * 0.6f, tz);

            SpawnFlash(muzzle, 0.09f, 0.85f, 0.1f);
            SpawnTracer(muzzle, end, 0.16f + (float)_rng.NextDouble() * 0.14f);
        }
    }

    private void SpawnArtilleryShot(SquadState atk, SquadState target)
    {
        float sx = atk.Position.X + ((float)_rng.NextDouble() - 0.5f) * 3.5f;
        float sz = atk.Position.Z + ((float)_rng.NextDouble() - 0.5f) * 1.5f;
        var muzzle = new Vector3(sx, TerrainTextures.SampleHeight(sx, sz) + 1.15f, sz);

        float tx = target.Position.X + ((float)_rng.NextDouble() - 0.5f) * 5.0f;
        float tz = target.Position.Z + ((float)_rng.NextDouble() - 0.5f) * 5.0f;
        var end = new Vector3(tx, TerrainTextures.SampleHeight(tx, tz) + 0.15f, tz);

        SpawnFlash(muzzle, 0.18f, 2.2f, 0.2f);
        Audio.AudioManager.PlaySfx3D(Audio.SoundIds.ArtilleryFire, muzzle);
        float dist = muzzle.DistanceTo(end);
        float arcH = Math.Clamp(dist * 0.28f, 5f, 18f);
        float life = Math.Clamp(0.85f + dist * 0.015f, 0.9f, 1.5f);
        _shells[_shellCursor++ % ShellPoolSize] = new ShellItem { Start = muzzle, End = end, Age = 0f, Life = life, ArcHeight = arcH };
    }

    public void SpawnManualArtilleryShell(Vector3 muzzle, Vector3 impact, float craterRadius, bool isSmoke)
    {
        SpawnFlash(muzzle, 0.18f, 2.2f, 0.2f);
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

    private void SpawnFlash(Vector3 pos, float life, float startScale, float endScale) =>
        _flashes[_flashCursor++ % FlashPoolSize] = new FlashItem { Pos = pos, Age = 0f, Life = life, StartScale = startScale, EndScale = endScale };

    private void SpawnTracer(Vector3 start, Vector3 end, float life) =>
        _tracers[_tracerCursor++ % TracerPoolSize] = new TracerItem { Start = start, End = end, Age = 0f, Life = life };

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
        // Flashes & Explosions
        int fVis = 0;
        for (int i = 0; i < FlashPoolSize; i++)
        {
            ref var f = ref _flashes[i];
            if (f.Life <= 0f || f.Age >= f.Life) { f.Life = 0f; continue; }
            f.Age += dt;
            if (f.Age >= f.Life) { f.Life = 0f; continue; }
            float t = f.Age / f.Life;
            float s = Mathf.Lerp(f.StartScale, f.EndScale, t);
            _flashMm.SetInstanceTransform(fVis++, new Transform3D(Basis.Identity.Scaled(new Vector3(s, s, s)), f.Pos));
        }
        _flashMm.VisibleInstanceCount = fVis;

        // Tracers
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

        // Artillery Shells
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
                    SpawnFlash(sh.End + new Vector3(0f, 0.7f, 0f), 0.38f, 3.2f, 0.1f);
                    SpawnMudBurst(sh.End, 10, 1.45f);
                    Audio.AudioManager.PlaySfx3D(Audio.SoundIds.ArtilleryImpact, sh.End);
                    float cr = sh.CraterRadius > 0.1f ? sh.CraterRadius : (1.45f + (float)_rng.NextDouble() * 0.95f);
                    ShellImpacted?.Invoke(sh.End, cr);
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

        // Mud Bursts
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
    }
}
