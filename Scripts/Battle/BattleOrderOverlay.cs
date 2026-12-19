using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>
/// Pooled 3D ground overlay rendering queued move/attack/garrison order lines, waypoint markers,
/// and queued frontline mortar targets without per-frame node/mesh churn.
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

    public override void _Ready()
    {
        var moveMat = MakeMat(new Color(0.40f, 0.92f, 0.52f, 0.85f));
        var atkMat = MakeMat(new Color(0.96f, 0.35f, 0.28f, 0.88f));
        var heMat = MakeMat(new Color(1.0f, 0.55f, 0.18f, 0.90f));
        var smokeMat = MakeMat(new Color(0.75f, 0.85f, 0.92f, 0.88f));

        var box = new BoxMesh { Size = new Vector3(1f, 0.04f, 1f) };
        var ring = new TorusMesh { InnerRadius = 0.78f, OuterRadius = 1.0f, Rings = 20 };

        _moveLines = CreatePool("MoveLines", box, moveMat);
        _moveRings = CreatePool("MoveRings", ring, moveMat);
        _atkLines = CreatePool("AtkLines", box, atkMat);
        _atkRings = CreatePool("AtkRings", ring, atkMat);
        _heRings = CreatePool("HeRings", ring, heMat);
        _smokeRings = CreatePool("SmokeRings", ring, smokeMat);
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

    private static StandardMaterial3D MakeMat(Color c) => new()
    {
        AlbedoColor = c,
        EmissionEnabled = true,
        Emission = c,
        EmissionEnergyMultiplier = 0.85f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
    };

    public void Sync(BattleSim sim, Alliance playerSide, IReadOnlySet<string> selectedIds)
    {
        int ml = 0, mr = 0, al = 0, ar = 0, hr = 0, sr = 0;

        foreach (var sq in sim.Squads)
        {
            if (sq.Side != playerSide || !sq.IsCombatEffective) continue;
            bool sel = selectedIds.Contains(sq.Id);
            float w = sel ? 0.14f : 0.08f;

            if (sq.Order is OrderKind.Move or OrderKind.Garrison or OrderKind.Assault && sq.Position.DistanceTo(sq.TargetPos) > 0.6f)
            {
                if (sq.Order == OrderKind.Assault)
                {
                    SetLine(_atkLines.Multimesh, ref al, sq.Position, sq.TargetPos, w);
                    SetRing(_atkRings.Multimesh, ref ar, sq.TargetPos, 0.75f);
                }
                else
                {
                    SetLine(_moveLines.Multimesh, ref ml, sq.Position, sq.TargetPos, w);
                    SetRing(_moveRings.Multimesh, ref mr, sq.TargetPos, 0.75f);
                }
            }
            else if (sq.Order == OrderKind.Attack && sq.TargetSquadId is not null)
            {
                var tgt = sim.GetSquad(sq.TargetSquadId);
                if (tgt is not null && tgt.IsAlive)
                {
                    SetLine(_atkLines.Multimesh, ref al, sq.Position, tgt.Position, w);
                    SetRing(_atkRings.Multimesh, ref ar, tgt.Position, 0.75f);
                }
            }

            if (sq.PendingMortar is { } pm)
            {
                if (pm.Kind == SquadMortarKind.HighExplosive)
                    SetRing(_heRings.Multimesh, ref hr, pm.TargetPos, 1.8f);
                else
                    SetRing(_smokeRings.Multimesh, ref sr, pm.TargetPos, 2.2f);
            }
        }

        _moveLines.Multimesh.VisibleInstanceCount = ml;
        _moveRings.Multimesh.VisibleInstanceCount = mr;
        _atkLines.Multimesh.VisibleInstanceCount = al;
        _atkRings.Multimesh.VisibleInstanceCount = ar;
        _heRings.Multimesh.VisibleInstanceCount = hr;
        _smokeRings.Multimesh.VisibleInstanceCount = sr;
    }

    private static void SetLine(MultiMesh mm, ref int idx, Vec2 from, Vec2 to, float width)
    {
        if (idx >= MaxEntries) return;
        float dist = from.DistanceTo(to);
        if (dist < 0.25f) return;
        float mx = (from.X + to.X) * 0.5f;
        float mz = (from.Z + to.Z) * 0.5f;
        float my = TerrainTextures.SampleHeight(mx, mz) + 0.18f;
        float yaw = MathF.Atan2(to.X - from.X, to.Z - from.Z);
        var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(width, 1f, dist));
        mm.SetInstanceTransform(idx++, new Transform3D(basis, new Vector3(mx, my, mz)));
    }

    private static void SetRing(MultiMesh mm, ref int idx, Vec2 pos, float radius)
    {
        if (idx >= MaxEntries) return;
        float y = TerrainTextures.SampleHeight(pos.X, pos.Z) + 0.20f;
        var basis = Basis.Identity.Scaled(new Vector3(radius, 1f, radius));
        mm.SetInstanceTransform(idx++, new Transform3D(basis, new Vector3(pos.X, y, pos.Z)));
    }
}
