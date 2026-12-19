using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

/// <summary>World-space billboard HP, Morale, and Suppression bars above a regiment.</summary>
public partial class RegimentBars : Node3D
{
    private ShaderMaterial _mat = null!;
    private MeshInstance3D _quad = null!;

    public override void _Ready()
    {
        _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Assets/Shaders/unit_bars.gdshader") };
        _quad = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(2.6f, 0.42f) },
            MaterialOverride = _mat,
            Layers = 2,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
    }

    public void UpdateState(Vector3 worldPos, SquadState squad)
    {
        Visible = squad.IsAlive;
        if (!squad.IsAlive) return;

        Position = worldPos;
        float hpRatio = Math.Clamp(squad.TotalHp / Math.Max(1f, squad.Def.TotalHp), 0f, 1f);
        float moraleRatio = squad.Def.IsUnbreakable ? 1f : Math.Clamp(squad.Morale / Math.Max(1f, squad.Def.Morale), 0f, 1f);
        float suppRatio = squad.Def.IsUnbreakable ? 0f : Math.Clamp(squad.Suppression / 100f, 0f, 1f);

        _mat.SetShaderParameter("hp_ratio", hpRatio);
        _mat.SetShaderParameter("morale_ratio", moraleRatio);
        _mat.SetShaderParameter("supp_ratio", suppRatio);
        _mat.SetShaderParameter("is_routed", squad.IsRouted);
        _mat.SetShaderParameter("side_color", squad.Side == Alliance.Entente
            ? new Color(0.32f, 0.58f, 0.88f)
            : new Color(0.84f, 0.30f, 0.25f));
    }
}
