using Godot;
using OverTheVeil.Core;

namespace OverTheVeil.Battle;

// Finding the squad under the cursor by its men, and the ring on the ground around them.
public partial class RegimentView
{
    private static readonly Color HostileRing = OrderStyle.Crimson;
    private const float SmallOnScreen = 170f, NearMen = 9f;

    /// <summary>The cursor is over this squad: a fainter ring shows what a click would take.</summary>
    public bool IsHovered { get; set; }
    /// <summary>The hovered squad would be attacked, not selected.</summary>
    public bool IsMarkedAsTarget { get; set; }

    private Color _ringColour;
    private Vector2 _ringHalf;

    private bool IsManUp(int i) => _isAnimatedInfantry && !_isRigged
        ? _soldiers.Locomotion.Soldiers[i].Alive : i < Math.Min(Squad.AliveModels, _slots.Length);

    private float BodyRadius => Squad.Def.ModelCount == 1 ? 2.4f : Squad.Def.Has(UnitTrait.Artillery) ? 1.5f : 0.75f;

    /// <summary>How close a point on the screen is to the nearest man: 0 on him, 1 at the edge of what still counts as him.</summary>
    public float Closeness(Camera3D camera, Vector2 at)
    {
        float best = float.MaxValue;
        float perMetre = camera.GetViewport().GetVisibleRect().Size.Y / (2f * MathF.Tan(Mathf.DegToRad(camera.Fov) * 0.5f));
        var eye = camera.GlobalPosition;
        var ahead = -camera.GlobalBasis.Z;
        float height = Squad.Def.ModelCount == 1 ? 1.4f : 0.8f;
        // Squads nowhere near the cursor need no look at each man.
        const float spread = 16f;
        var middle = new Vector3(Squad.Position.X, TerrainTextures.SampleHeight(Squad.Position.X, Squad.Position.Z), Squad.Position.Z);
        float away = (middle - eye).Dot(ahead);
        if (away < -spread) return best;
        if (away > spread * 1.5f && camera.UnprojectPosition(middle).DistanceTo(at) > spread * perMetre / (away - spread) * 1.5f) return best;
        Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
        for (int i = 0; i < _soldierWorldPos.Length; i++)
        {
            if (!IsManUp(i)) continue;
            var body =_soldierWorldPos[i] + new Vector3(0f, height, 0f);
            float depth = (body - eye).Dot(ahead);
            if (depth < 0.5f) continue;
            float reach = MathF.Max(13f, BodyRadius * perMetre / depth);
            var seen = camera.UnprojectPosition(body);
            best = MathF.Min(best, seen.DistanceTo(at) / reach);
            min = min.Min(seen);
            max = max.Max(seen);
        }
        if (best < 1f || min.X > max.X) return best;
        // Seen from far off the squad is one small patch, and the gaps between its men belong to it. A man hit directly still counts for more.
        var patch = new Rect2(min, max - min).Grow(NearMen);
        return MathF.Max(patch.Size.X, patch.Size.Y) <= SmallOnScreen && patch.HasPoint(at) ? 0.99f : best;
    }

    public bool HasManIn(Camera3D camera, Rect2 box)
    {
        for (int i = 0; i < _soldierWorldPos.Length; i++)
        {
            var body = _soldierWorldPos[i] + new Vector3(0f, 0.8f, 0f);
            if (IsManUp(i) && !camera.IsPositionBehind(body) && box.HasPoint(camera.UnprojectPosition(body))) return true;
        }
        return false;
    }

    /// <summary>Lays the ring around the men as they stand now, in line, in column or in a shell hole.</summary>
    private void FitRing(bool selected, Vector3 centre)
    {
        bool shown = Squad.IsAlive && (selected || IsHovered);
        bool appeared = shown && !_selectionRing.Visible;
        _selectionRing.Visible = shown;
        if (!shown) return;

        float yaw = Squad.March.Blend > 0.5f ? _visualYaw : MathF.Atan2(Squad.FormationFacing.X, Squad.FormationFacing.Z);
        Vector2 right = new(MathF.Cos(yaw), -MathF.Sin(yaw)), ahead = new(MathF.Sin(yaw), MathF.Cos(yaw));
        Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
        for (int i = 0; i < _soldierWorldPos.Length; i++)
        {
            if (!IsManUp(i)) continue;
            var off = new Vector2(_soldierWorldPos[i].X - centre.X, _soldierWorldPos[i].Z - centre.Z);
            var local = new Vector2(off.Dot(right), off.Dot(ahead));
            min = min.Min(local);
            max = max.Max(local);
        }
        if (min.X > max.X) min = max = Vector2.Zero;
        var half = (max - min) * 0.5f + Vector2.One * (BodyRadius + 0.55f);
        _ringHalf = appeared ? half : _ringHalf.Lerp(half, 0.2f); // a man falling at the edge does not make it jump
        var middle = (min + max) * 0.5f;
        _selectionRing.Position = centre + new Vector3(right.X * middle.X + ahead.X * middle.Y, 0f, right.Y * middle.X + ahead.Y * middle.Y);
        _selectionRing.Rotation = new Vector3(0f, yaw, 0f);
        _selectionRing.Size = new Vector3(_ringHalf.X * 2f, 5f, _ringHalf.Y * 2f);
        _selectionRing.Modulate = IsMarkedAsTarget ? new Color(HostileRing, 0.8f) : new Color(_ringColour, selected ? 0.85f : 0.4f);
    }
}
