using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Pooled 3D ground overlay rendering queued move/attack/garrison order lines and crisp brass/tactical
/// ground reticle quads (replacing bulky neon TorusMesh rings) without per-frame node churn.
/// </summary>
public partial class BattleOrderOverlay : Node3D
{
    private const int MaxEntries = 48;

    private MultiMeshInstance3D _moveLines = null!;
    private MultiMeshInstance3D _moveRings = null!;
    private MultiMeshInstance3D _atkLines = null!;
    private MultiMeshInstance3D _atkRings = null!;
    private MultiMeshInstance3D _heRings = null!;
    private MultiMeshInstance3D _smokeRings = null!;
    private MultiMeshInstance3D _artilleryRings = null!;

    public override void _Ready()
    {
        var moveMat = MakeLineMat(new Color(0.58f, 0.86f, 0.54f, 0.78f));
        var atkMat = MakeLineMat(new Color(0.95f, 0.36f, 0.24f, 0.82f));

        var box = new BoxMesh { Size = new Vector3(1f, 0.025f, 1f) };
        var reticle = new PlaneMesh { Size = new Vector2(2f, 2f) };

        _moveLines = CreatePool("MoveLines", box, moveMat);
        _moveRings = CreatePool("MoveRings", reticle, MakeReticleMat(new Color(0.68f, 0.86f, 0.52f, 0.82f)));
        _atkLines = CreatePool("AtkLines", box, atkMat);
        _atkRings = CreatePool("AtkRings", reticle, MakeReticleMat(new Color(0.98f, 0.42f, 0.24f, 0.86f)));
        _heRings = CreatePool("HeRings", reticle, MakeReticleMat(new Color(1.0f, 0.62f, 0.22f, 0.88f)));
        _smokeRings = CreatePool("SmokeRings", reticle, MakeReticleMat(new Color(0.76f, 0.84f, 0.90f, 0.80f)));

        var artilleryMat = MakeReticleMat(new Color(1.0f, 0.62f, 0.22f, 0.88f));
        artilleryMat.NoDepthTest = true; // these flat rings are wide enough to sink into uneven ground
        _artilleryRings = CreatePool("ArtilleryRings", reticle, artilleryMat);
    }

    private MultiMeshInstance3D CreatePool(string name, Mesh mesh, Material mat)
    {
        var mmi = new MultiMeshInstance3D
        {
            Name = name,
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = mat,
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = MaxEntries,
                VisibleInstanceCount = 0,
            },
        };
        AddChild(mmi);
        return mmi;
    }

    private static StandardMaterial3D MakeLineMat(Color c) => new()
    {
        AlbedoColor = c,
        EmissionEnabled = true,
        Emission = c,
        EmissionEnergyMultiplier = 0.72f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
    };

    private static StandardMaterial3D MakeReticleMat(Color c) => new()
    {
        AlbedoTexture = DecalTextures.Reticle(),
        AlbedoColor = c,
        EmissionEnabled = true,
        EmissionTexture = DecalTextures.Reticle(),
        Emission = c,
        EmissionEnergyMultiplier = 0.75f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    public void Sync(BattleSim sim, Alliance playerSide, IReadOnlySet<string> selectedIds)
    {
        int ml = 0, mr = 0, al = 0, ar = 0, hr = 0, sr = 0, gr = 0;

        foreach (var sq in sim.Squads)
        {
            if (sq.Side != playerSide || !sq.IsCombatEffective) continue;
            bool sel = selectedIds.Contains(sq.Id);
            float w = sel ? 0.11f : 0.065f;

            if (sq.Order is OrderKind.Move or OrderKind.Garrison or OrderKind.Assault && sq.Position.DistanceTo(sq.TargetPos) > 0.6f)
            {
                if (sq.Order == OrderKind.Assault)
                {
                    SetLine(_atkLines.Multimesh, ref al, sq.Position, sq.TargetPos, w);
                    SetRing(_atkRings.Multimesh, ref ar, sq.TargetPos, 0.85f);
                }
                else
                {
                    SetLine(_moveLines.Multimesh, ref ml, sq.Position, sq.TargetPos, w);
                    SetRing(_moveRings.Multimesh, ref mr, sq.TargetPos, 0.85f);
                }
            }
            else if (sq.Order == OrderKind.Attack && sq.TargetSquadId is not null)
            {
                var tgt = sim.GetSquad(sq.TargetSquadId);
                if (tgt is not null && tgt.IsAlive)
                {
                    SetLine(_atkLines.Multimesh, ref al, sq.Position, tgt.Position, w);
                    SetRing(_atkRings.Multimesh, ref ar, tgt.Position, 0.85f);
                }
            }

            if (sq.PendingMortar is { } pm)
            {
                if (pm.Kind == SquadMortarKind.HighExplosive)
                    SetRing(_heRings.Multimesh, ref hr, pm.TargetPos, 2.0f);
                else
                    SetRing(_smokeRings.Multimesh, ref sr, pm.TargetPos, 2.4f);
            }
        }

        foreach (var q in sim.Artillery.QueuedOrders)
        {
            if (sim.GetSquad(q.BatterySquadId) is not { } gun || gun.Side != playerSide) continue;
            SetArtilleryRings(sim, gun, q, ref gr, ref sr);
        }

        _moveLines.Multimesh.VisibleInstanceCount = ml;
        _moveRings.Multimesh.VisibleInstanceCount = mr;
        _atkLines.Multimesh.VisibleInstanceCount = al;
        _atkRings.Multimesh.VisibleInstanceCount = ar;
        _heRings.Multimesh.VisibleInstanceCount = hr;
        _smokeRings.Multimesh.VisibleInstanceCount = sr;
        _artilleryRings.Multimesh.VisibleInstanceCount = gr;
    }

    /// <summary>Fire orders given while paused: one ring per lift, matching the real shell pattern or smoke cloud.</summary>
    private void SetArtilleryRings(BattleSim sim, SquadState gun, PendingArtilleryOrder q, ref int gr, ref int sr)
    {
        bool point = q.Mode == ArtilleryFireMode.PointBombardment;
        bool smoke = q.Mode == ArtilleryFireMode.SmokeBarrage
            || (point && sim.Artillery.GetLoadedOrdnance(gun.Id) == ArtilleryOrdnance.Smoke);
        float rangingError = sim.Artillery.RangingErrorFor(gun, q.StartPos);
        int lifts = point ? 1 : 5;
        for (int i = 0; i < lifts; i++)
        {
            var center = q.StartPos + (q.EndPos - q.StartPos) * (lifts == 1 ? 0f : i / (lifts - 1f));
            if (smoke)
                SetRing(_smokeRings.Multimesh, ref sr, center, ArtillerySystem.SmokeRadiusFor(ArtillerySystem.SpecFor(gun.Def)));
            else
                SetEllipse(_artilleryRings.Multimesh, ref gr, center, sim.Artillery.SpreadFor(gun, center, rangingError));
        }
    }

    private static void SetEllipse(MultiMesh mm, ref int idx, Vec2 pos, ShellSpread spread)
    {
        if (idx >= MaxEntries) return;
        float y = TerrainTextures.SampleHeight(pos.X, pos.Z) + 0.12f;
        var basis = new Basis(Vector3.Up, MathF.Atan2(spread.Axis.X, spread.Axis.Z))
            * Basis.FromScale(new Vector3(spread.AcrossRange, 1f, spread.AlongRange));
        mm.SetInstanceTransform(idx++, new Transform3D(basis, new Vector3(pos.X, y, pos.Z)));
    }

    private static void SetLine(MultiMesh mm, ref int idx, Vec2 from, Vec2 to, float width)
    {
        if (idx >= MaxEntries) return;
        float dist = from.DistanceTo(to);
        if (dist < 0.25f) return;
        float mx = (from.X + to.X) * 0.5f;
        float mz = (from.Z + to.Z) * 0.5f;
        float my = TerrainTextures.SampleHeight(mx, mz) + 0.12f;
        float yaw = MathF.Atan2(to.X - from.X, to.Z - from.Z);
        var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(width, 1f, dist));
        mm.SetInstanceTransform(idx++, new Transform3D(basis, new Vector3(mx, my, mz)));
    }

    private static void SetRing(MultiMesh mm, ref int idx, Vec2 pos, float radius)
    {
        if (idx >= MaxEntries) return;
        float y = TerrainTextures.SampleHeight(pos.X, pos.Z) + 0.12f;
        var basis = Basis.Identity.Scaled(new Vector3(radius, 1f, radius));
        mm.SetInstanceTransform(idx++, new Transform3D(basis, new Vector3(pos.X, y, pos.Z)));
    }
}
