using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// The selected city, along the bottom of the screen: who holds it, how orderly and how well defended it is, its buildings,
/// what can be built and recruited, and what is on the way. ProvincePanelHud.Cards.cs makes the cards.
/// </summary>
public partial class ProvincePanelHud : PanelContainer
{
    private const float PanelHeight = 236f, LogBarHeight = 38f;

    private readonly VBoxContainer _root = UiParts.Column(8);
    private string? _cityId;
    private CampaignSim _sim = null!;
    private Alliance _playerAlliance;
    private Action? _onChanged;
    private UiKit.HoverTooltipCard? _hoverCard;
    private CityState _city = null!;
    private ProvinceState _province = null!;
    private ResourceBundle _purse;

    public event Action? Closed;

    public void SetHoverCard(UiKit.HoverTooltipCard card) => _hoverCard = card;

    public override void _Ready()
    {
        Visible = false;
        CustomMinimumSize = new Vector2(0, PanelHeight);
        SetAnchorsPreset(LayoutPreset.BottomWide);
        (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (16f, -16f, -PanelHeight - LogBarHeight - 2f, -LogBarHeight - 2f);
        UiKit.StylePanel(this, WarRoomTheme.FrameKind.Brass, padH: 14, padV: 9);
        AddChild(_root);
    }

    public void ShowCity(string? cityId, CampaignSim sim, Alliance playerAlliance, Action onChanged)
    {
        _cityId = cityId;
        _sim = sim;
        _playerAlliance = playerAlliance;
        _onChanged = onChanged;
        Refresh();
    }

    public void Refresh()
    {
        foreach (Node c in _root.GetChildren())
        {
            _root.RemoveChild(c);
            c.QueueFree();
        }
        Visible = _cityId is not null;
        if (_cityId is null) return;

        _city = _sim.Provinces.GetCity(_cityId);
        _province = _sim.Provinces.GetProvince(_city.Def.ProvinceId);
        _purse = GameStateNode.Instance.State.GetResources(_playerAlliance);
        bool owned = _city.OwnerAlliance == _playerAlliance;

        var header = UiParts.Row(16);
        _root.AddChild(header);
        AddFacts(header);
        header.AddChild(UiParts.Wide(new Control { MouseFilter = MouseFilterEnum.Ignore }));
        if (owned) AddPolicies(header);
        header.AddChild(Small("X", 32, "Close (Esc)", () =>
        {
            _cityId = null;
            Visible = false;
            Closed?.Invoke();
        }));

        var columns = UiParts.Row(14);
        _root.AddChild(columns);
        columns.AddChild(BuildingsColumn(owned));
        if (!owned) return;
        columns.AddChild(ConstructionColumn());
        columns.AddChild(RecruitColumn());
        columns.AddChild(QueueColumn());
    }

    /// <summary>Owner, order, garrison and fort, each with its own sign.</summary>
    private void AddFacts(HBoxContainer header)
    {
        string kind = _city.Def.Tier switch { SettlementTier.Capital => "Capital", SettlementTier.MajorCity => "Major city", _ => "Town" };
        int points = _sim.PointsToGain(_city);
        string worth = points switch { 0 => "", 1 => ", worth 1 victory point", _ => $", worth {points} victory points" };
        header.AddChild(UiParts.Row(10,
            UiParts.Picture(NationalFlags.Picture(_city.OwnerFaction), 48f, 32f),
            UiParts.Column(0,
                UiParts.Text(_city.Def.Name, 19, bold: true),
                UiParts.Text($"{kind} in {_province.Def.Name}, held by {FactionInfo.DisplayName(_city.OwnerFaction)}{worth}", 12, UiParts.Quiet))));

        int order = _province.PublicOrder;
        var colour = order < CityBadges.RestlessOrder ? UiParts.Bad : _city.RecentConquestUnrest > 0 ? UiParts.Fair : UiParts.Good;
        string mood = order >= 90 ? "Loyal" : order >= CityBadges.RestlessOrder ? "Orderly" : "Restless";
        bool garrisoned = _sim.Armies.Any(a => !a.IsGarrison && a.Owner == _city.OwnerAlliance && a.GarrisonedCityId is not null
            && _sim.Provinces.GetCity(a.GarrisonedCityId).Def.ProvinceId == _province.Def.Id);
        string orderTip = $"Public order in {_province.Def.Name} is {order} of 100. Below {CityBadges.RestlessOrder} the province produces less, from 90 it produces a tenth more."
            + (_city.RecentConquestUnrest > 0 ? " Unrest after the conquest still lowers it here." : "")
            + (garrisoned ? " An army in one of its cities adds 5 a turn." : "");
        var orderSign = UiParts.Column(5, UiParts.Text($"{mood}, order {order}", 14, colour.Lightened(0.2f)),
            new MeterBar(order / 100f, colour, 130f, 8f, null, CityBadges.RestlessOrder / 100f));
        orderSign.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(Tipped(orderSign, orderTip));

        header.AddChild(Fact(UiIconId.Manpower, $"{_city.EstimatedGarrisonRegiments} regiments", "Garrison",
            $"These regiments defend the city even with no army in it. They are at {_city.GarrisonHealthRatio * 100f:0}% of their strength."));
        if (_city.BuiltFortLevel > 0)
        {
            bool damaged = _city.FortDamage >= FortWorks.WorthRepairing;
            string state = !damaged ? "Fort" : _city.IsRepairingFort ? "Fort, being repaired" : $"Fort, {_city.FortDamage * 100f:0}% shelled";
            header.AddChild(Fact(UiIconId.Fort, damaged ? $"Level {_city.FortLevel} of {_city.BuiltFortLevel}" : $"Level {_city.FortLevel}", state,
                "The higher the fort, the harder the city is to storm. Guns knock forts down.", damaged ? UiParts.Bad : null));
        }
        else
        {
            header.AddChild(Fact(UiIconId.Fort, "None", "Fort", "Nothing but the garrison protects this city."));
        }
    }

    private void AddPolicies(HBoxContainer header)
    {
        var taxes = UiParts.Row(3, UiParts.Text("Taxes ", 13, UiParts.Quiet));
        foreach (var (rate, tip) in new[]
                 {
                     (TaxRate.Low, "Low taxes: a quarter less money, public order rises by 5 a turn."),
                     (TaxRate.Normal, "Normal taxes: public order rises by 1 a turn."),
                     (TaxRate.High, "High taxes: 30% more money, public order falls by 6 a turn."),
                 })
        {
            bool chosen = _province.Tax == rate;
            var button = Small(rate.ToString(), 62, tip, () =>
            {
                if (chosen) return;
                _sim.Provinces.SetTaxRate(_province.Def.Id, rate, _playerAlliance);
                _onChanged?.Invoke();
            });
            if (chosen) UiKit.StyleParchmentButton(button);
            taxes.AddChild(button);
        }
        header.AddChild(taxes);

        bool whole = _sim.Provinces.ControlsEntireProvince(_province.Def.Id, _playerAlliance);
        var next = (ProvincialEdict)(((int)_province.Edict + 1) % Enum.GetValues<ProvincialEdict>().Length);
        var edict = EdictCatalog.Get(_province.Edict);
        var edictButton = Small(whole && _province.Edict != ProvincialEdict.None ? edict.Name : "No edict", 150,
            whole ? $"{edict.Describe()} Click for the next, {EdictCatalog.Get(next).Describe()}" : $"Hold every city in {_province.Def.Name} to enact an edict here.",
            () =>
            {
                _sim.Provinces.TrySetEdict(_province.Def.Id, next, _playerAlliance);
                _onChanged?.Invoke();
            });
        edictButton.Disabled = !whole;
        if (_province.Edict == ProvincialEdict.VeilSanction) UiKit.StyleAetherButton(edictButton);
        header.AddChild(UiParts.Row(3, UiParts.Text("Edict ", 13, UiParts.Quiet), edictButton));
    }

    private Control Fact(UiIconId icon, string value, string label, string tip, Color? colour = null) =>
        Tipped(UiParts.Row(7, UiParts.Icon(icon, 26f), UiParts.Column(0, UiParts.Text(value, 14, colour), UiParts.Text(label, 12, UiParts.Quiet))), tip);

    private Button Small(string text, int width, string tip, Action onPressed)
    {
        var button = UiKit.MakeButton(text, onPressed, width);
        button.CustomMinimumSize = new Vector2(width, 30f);
        button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        button.AddThemeFontSizeOverride("font_size", 13);
        button.FocusMode = FocusModeEnum.None;
        return Tipped(button, tip);
    }

    private T Tipped<T>(T control, string tip) where T : Control
    {
        control.MouseFilter = MouseFilterEnum.Stop;
        if (_hoverCard is not null) UiKit.BindHoverTip(control, _hoverCard, tip);
        return control;
    }
}
