using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>Top-right docked strategic minimap showing 1914 Europe, cities, armies, and camera focus.</summary>
public partial class CampaignMinimap : Control
{
    private readonly CampaignSim _sim;
    private readonly CampaignCameraController _cam;
    private readonly Func<string?> _getSelectedArmyId;
    private Texture2D? _mapTex;
    private bool _panning;

    public CampaignMinimap(CampaignSim sim, CampaignCameraController cam, Func<string?> getSelectedArmyId)
    {
        _sim = sim;
        _cam = cam;
        _getSelectedArmyId = getSelectedArmyId;
        CustomMinimumSize = new Vector2(220, 146);
    }

    public void SetPoliticalTexture(Texture2D tex)
    {
        _mapTex = tex;
        QueueRedraw();
    }

    private Vector2 ToMap(float wx, float wz) => new(
        (wx / EuropeMapData.MapWidth + 0.5f) * Size.X,
        (wz / EuropeMapData.MapDepth + 0.5f) * Size.Y);

    private (float X, float Z) ToWorld(Vector2 m) => (
        (m.X / Math.Max(1f, Size.X) - 0.5f) * EuropeMapData.MapWidth,
        (m.Y / Math.Max(1f, Size.Y) - 0.5f) * EuropeMapData.MapDepth);

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            _panning = mb.Pressed;
            if (mb.Pressed) Pan(mb.Position);
            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion mm && _panning)
        {
            Pan(mm.Position);
            AcceptEvent();
        }
    }

    private void Pan(Vector2 localPos)
    {
        var (x, z) = ToWorld(localPos);
        _cam.PanTo(x, z);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.08f, 0.11f, 0.14f, 0.95f), true);
        if (_mapTex is not null)
            DrawTextureRect(_mapTex, new Rect2(Vector2.Zero, Size), false);

        DrawRect(new Rect2(Vector2.Zero, Size), WarRoomTheme.Brass.Darkened(0.15f), false, 1.2f);
        // Subtle inner brass corner ticks
        float tick = 8f;
        var tickCol = WarRoomTheme.BrassBright;
        DrawLine(new Vector2(2f, 2f), new Vector2(2f + tick, 2f), tickCol, 1.4f);
        DrawLine(new Vector2(2f, 2f), new Vector2(2f, 2f + tick), tickCol, 1.4f);
        DrawLine(new Vector2(Size.X - 2f, 2f), new Vector2(Size.X - 2f - tick, 2f), tickCol, 1.4f);
        DrawLine(new Vector2(Size.X - 2f, 2f), new Vector2(Size.X - 2f, 2f + tick), tickCol, 1.4f);
        DrawLine(new Vector2(2f, Size.Y - 2f), new Vector2(2f + tick, Size.Y - 2f), tickCol, 1.4f);
        DrawLine(new Vector2(2f, Size.Y - 2f), new Vector2(2f, Size.Y - 2f - tick), tickCol, 1.4f);
        DrawLine(new Vector2(Size.X - 2f, Size.Y - 2f), new Vector2(Size.X - 2f - tick, Size.Y - 2f), tickCol, 1.4f);
        DrawLine(new Vector2(Size.X - 2f, Size.Y - 2f), new Vector2(Size.X - 2f, Size.Y - 2f - tick), tickCol, 1.4f);

        foreach (var city in EuropeMapData.Cities)
        {
            var p = ToMap(city.X, city.Z);
            float r = city.Tier switch
            {
                SettlementTier.Capital => 3.4f,
                SettlementTier.MajorCity => 2.3f,
                _ => 1.6f,
            };
            var cs = _sim.Provinces.GetCity(city.Id);
            var fc = FactionInfo.PoliticalColor(cs.OwnerFaction);
            DrawCircle(p, r + 0.6f, new Color(0.08f, 0.06f, 0.05f, 0.9f));
            DrawCircle(p, r, new Color(fc.R, fc.G, fc.B).Lightened(0.28f));
        }

        string? selId = _getSelectedArmyId();
        foreach (var army in _sim.Armies)
        {
            var p = ToMap(army.WorldPos.X, army.WorldPos.Z);
            Color c = army.Owner == Alliance.Entente
                ? new Color(0.32f, 0.66f, 1.0f)
                : new Color(0.95f, 0.34f, 0.30f);
            float r = 1.9f + 0.75f * (int)ArmySizes.Of(army);
            if (army.Id == selId)
                DrawCircle(p, r + 2f, WarRoomTheme.BrassBright);
            DrawCircle(p, r, c);
        }

        var camP = ToMap(_cam.Focus.X, _cam.Focus.Z);
        float boxW = Math.Clamp(_cam.Zoom * 0.78f, 14f, 96f);
        float boxH = boxW * 0.62f;
        DrawRect(new Rect2(camP - new Vector2(boxW * 0.5f, boxH * 0.5f), new Vector2(boxW, boxH)), Colors.White, false, 1.3f);
    }
}
