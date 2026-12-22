using System.Runtime.InteropServices;
using Godot;

namespace OverTheVeil.Campaign;

/// <summary>
/// Paints on the ground how far the selected army can still march this turn and where enemy armies would stop it.
/// The terrain shader draws both from one small picture: R = movement left on arrival, G = how deep inside an enemy's reach.
/// </summary>
public sealed class MapReachOverlay
{
    private const float Margin = 3.5f; // values go on a little past the edge, so that the edge can be drawn as a smooth line

    private readonly ShaderMaterial _ground;
    private readonly float[] _values = new float[FreeRoamNav.GridW * FreeRoamNav.GridH * 2];
    private ImageTexture? _texture;

    public MapReachOverlay(ShaderMaterial ground) => _ground = ground;

    public void Hide() => _ground.SetShaderParameter("show_reach", false);

    public void Show(FreeRoamNav nav, Army army, IEnumerable<SectorPoint> enemies)
    {
        float[]? cost = army.CanMove ? nav.CostField(army.WorldPos, army.FreeMp + Margin) : null;
        var threats = enemies.ToList();
        for (int cell = 0; cell < FreeRoamNav.GridW * FreeRoamNav.GridH; cell++)
        {
            var at = nav.CellToWorld(cell);
            float danger = -Margin;
            foreach (var enemy in threats) danger = Math.Max(danger, CampaignSim.ZoneOfControlRadius - at.DistanceTo(enemy));
            _values[cell * 2] = cost is null ? -Margin : Math.Clamp(army.FreeMp - cost[cell], -Margin, Margin);
            _values[cell * 2 + 1] = danger;
        }
        var image = Image.CreateFromData(FreeRoamNav.GridW, FreeRoamNav.GridH, false, Image.Format.Rgf, MemoryMarshal.AsBytes<float>(_values).ToArray());
        if (_texture is null)
        {
            _texture = ImageTexture.CreateFromImage(image);
            _ground.SetShaderParameter("reach_map", _texture);
        }
        else
        {
            _texture.Update(image);
        }
        _ground.SetShaderParameter("show_reach", true);
    }
}
