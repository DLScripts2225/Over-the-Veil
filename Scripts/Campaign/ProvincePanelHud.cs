using Godot;
using OverTheVeil.App;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

/// <summary>
/// Bottom Province &amp; City management panel (zero sliders — stacked multi-row GridContainers):
/// building slots, construction queue, recruitment queue, Public Order, tax toggle, and Provincial Edicts.
/// </summary>
public partial class ProvincePanelHud : PanelContainer
{
    private readonly VBoxContainer _root = new();
    private string? _cityId;
    private CampaignSim _sim = null!;
    private Alliance _playerAlliance;
    private Action? _onChanged;
    private UiKit.HoverTooltipCard? _hoverCard;

    public event Action? Closed;

    public void SetHoverCard(UiKit.HoverTooltipCard card) => _hoverCard = card;

    public override void _Ready()
    {
        Visible = false;
        CustomMinimumSize = new Vector2(0, 198);
        SetAnchorsPreset(LayoutPreset.BottomWide);
        OffsetTop = -238;
        OffsetBottom = -38;
        OffsetLeft = 16;
        OffsetRight = -16;

        UiKit.StylePanel(this, WarRoomTheme.FrameKind.Brass, padH: 12, padV: 8);
        _root.AddThemeConstantOverride("separation", 6);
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
        foreach (Node c in _root.GetChildren()) c.QueueFree();
        if (_cityId is null) { Visible = false; return; }

        var cs = _sim.Provinces.GetCity(_cityId);
        var prov = _sim.Provinces.GetProvince(cs.Def.ProvinceId);
        bool ownedByPlayer = cs.OwnerAlliance == _playerAlliance;
        bool fullProvince = _sim.Provinces.ControlsEntireProvince(prov.Def.Id, _playerAlliance);
        Visible = true;

        // Header row: City & Province + Public Order + Tax + Edicts + Close
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        _root.AddChild(header);
        var purse = GameStateNode.Instance.State.GetResources(_playerAlliance);

        string tierTag = cs.Def.Tier switch
        {
            SettlementTier.Capital => "Capital",
            SettlementTier.MajorCity => "Major City",
            _ => "Town",
        };
        bool garrisonStabilized = _sim.Armies.Any(a =>
            !a.IsGarrison && a.Owner == cs.OwnerAlliance && a.GarrisonedCityId is not null &&
            _sim.Provinces.CitiesInProvince(prov.Def.Id).Any(c => c.Def.Id == a.GarrisonedCityId));
        string stabilityTag = cs.RecentConquestUnrest > 0 ? $"  •  Unrest: -{cs.RecentConquestUnrest}" : "";
        if (garrisonStabilized) stabilityTag += "  •  Garrisoned (+5 Order)";
        var title = UiKit.MakeLabel(
            $"{cs.Def.Name} ({prov.Def.Name})  •  {FactionInfo.DisplayName(cs.OwnerFaction)}  •  {tierTag}  •  Garrison: {cs.EstimatedGarrisonRegiments}  •  Recruit: {cs.RecruitCapacityPerTurn}/t  •  Order: {prov.PublicOrder}/100{stabilityTag}",
            14, UiKit.Parchment, HorizontalAlignment.Left);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);

        if (ownedByPlayer)
        {
            foreach (TaxRate tr in Enum.GetValues<TaxRate>())
            {
                var rate = tr;
                string taxTip = rate switch
                {
                    TaxRate.Low => "Low Tax: -25% Treasury tax income, +5 Public Order/turn.",
                    TaxRate.Normal => "Normal Tax: Standard Treasury income, +1 Public Order/turn.",
                    TaxRate.High => "High Tax: +30% Treasury tax income, -6 Public Order/turn. (<50 Order reduces output.)",
                    _ => "Set provincial tax rate.",
                };
                var tb = UiKit.MakeButton($"Tax: {rate}", () =>
                {
                    _sim.Provinces.SetTaxRate(prov.Def.Id, rate, _playerAlliance);
                    _onChanged?.Invoke();
                }, 84);
                tb.CustomMinimumSize = new Vector2(84, 28);
                tb.AddThemeFontSizeOverride("font_size", 11);
                tb.FocusMode = FocusModeEnum.None;
                tb.Disabled = prov.Tax == rate;
                BindTip(tb, taxTip);
                header.AddChild(tb);
            }

            string edictTip = fullProvince
                ? $"{EdictCatalog.Get(prov.Edict).Describe()} Click for {EdictCatalog.Get(NextEdict(prov.Edict)).Describe()}"
                : "Provincial Edict: Control every city in this province to enact an edict.";
            var edictBtn = UiKit.MakeButton(
                fullProvince ? $"Edict: {EdictCatalog.Get(prov.Edict).Name}" : "Edict (Hold Prov)",
                () =>
                {
                    if (!fullProvince) return;
                    _sim.Provinces.TrySetEdict(prov.Def.Id, NextEdict(prov.Edict), _playerAlliance);
                    _onChanged?.Invoke();
                }, 150);
            edictBtn.CustomMinimumSize = new Vector2(150, 28);
            edictBtn.AddThemeFontSizeOverride("font_size", 11);
            edictBtn.FocusMode = FocusModeEnum.None;
            edictBtn.Disabled = !fullProvince;
            if (prov.Edict == ProvincialEdict.VeilSanction)
                UiKit.StyleAetherButton(edictBtn);
            BindTip(edictBtn, edictTip);
            header.AddChild(edictBtn);
        }

        var closeBtn = UiKit.MakeButton("X", () =>
        {
            _cityId = null;
            Visible = false;
            Closed?.Invoke();
        }, 32);
        closeBtn.CustomMinimumSize = new Vector2(32, 28);
        closeBtn.AddThemeFontSizeOverride("font_size", 13);
        closeBtn.FocusMode = FocusModeEnum.None;
        BindTip(closeBtn, "Close province panel (Esc)");
        header.AddChild(closeBtn);

        // Body: 3 stacked-grid columns (Existing Slots | Construct New | Recruit) — ZERO horizontal sliders
        var cols = new HBoxContainer();
        cols.AddThemeConstantOverride("separation", 14);
        _root.AddChild(cols);

        // Column 1: Built & Queued
        var builtCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        builtCol.AddThemeConstantOverride("separation", 4);
        cols.AddChild(builtCol);
        builtCol.AddChild(UiKit.MakeLabel($"Built Slots ({cs.Buildings.Count}/{cs.MaxSlots})", 13, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left));

        var slotGrid = new GridContainer { Columns = 2 };
        slotGrid.AddThemeConstantOverride("h_separation", 6);
        slotGrid.AddThemeConstantOverride("v_separation", 4);
        builtCol.AddChild(slotGrid);
        foreach (var b in cs.Buildings)
        {
            var spec = BuildingCatalog.Get(b.Type);
            bool canUp = ownedByPlayer && b.Level < spec.MaxLevel;
            string effect = DescribeBuilding(spec);
            string? short_ = canUp ? purse.Shortfall(ProvinceManager.BuildCost(cs, b.Type)) : null;
            bool queued = cs.BuildQueue.Any(q => q.Type == b.Type);
            string tip = !canUp ? b.Level >= spec.MaxLevel ? $"{effect} Highest level." : effect
                : queued ? $"{effect} Level {b.Level + 1} is being built."
                : $"{effect} Level {b.Level + 1} costs {ProvinceManager.BuildCost(cs, b.Type).InWords()} and takes {Turns(spec.BuildTurns)}. {short_}";
            var btn = UiKit.MakeIconButton(IconForBuilding(b.Type), $"{spec.Name} Lv{b.Level}", () =>
            {
                if (_sim.TryQueueBuilding(cs.Def.Id, b.Type))
                    _onChanged?.Invoke();
            }, 130, 30, 11, false, tip);
            btn.Disabled = !canUp || queued || short_ is not null;
            BindTip(btn, tip);
            slotGrid.AddChild(btn);
        }
        if (cs.BuiltFortLevel > 0 && cs.FortDamage >= FortWorks.WorthRepairing) slotGrid.AddChild(FortRepair(cs, ownedByPlayer));

        if (cs.BuildQueue.Count > 0|| cs.RecruitQueue.Count > 0)
        {
            string bq = string.Join(", ", cs.BuildQueue.Select(q => $"{BuildingCatalog.Get(q.Type).Name} ({q.TurnsRemaining}t)"));
            string rq = string.Join(", ", cs.RecruitQueue.Select(q => $"{UnitRoster.Get(q.UnitId).Name} ({q.TurnsRemaining}t)"));
            builtCol.AddChild(UiKit.MakeLabel($"Queues: {bq} {rq}".Trim(), 11, UiKit.Parchment.Darkened(0.15f), HorizontalAlignment.Left));
        }

        // Column 2: Construct New
        if (ownedByPlayer && cs.Buildings.Count + cs.BuildQueue.Count < cs.MaxSlots)
        {
            var buildCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            buildCol.AddThemeConstantOverride("separation", 4);
            cols.AddChild(buildCol);
            buildCol.AddChild(UiKit.MakeLabel("Construct Building", 13, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left));

            var bGrid = new GridContainer { Columns = 3 };
            bGrid.AddThemeConstantOverride("h_separation", 6);
            bGrid.AddThemeConstantOverride("v_separation", 4);
            buildCol.AddChild(bGrid);

            var candidates = BuildingCatalog.All.Values
                .Where(s => ProvinceManager.CanConstructAt(cs, s.Type))
                .Where(s => cs.Buildings.All(b => b.Type != s.Type) && cs.BuildQueue.All(q => q.Type != s.Type));

            foreach (var spec in candidates)
            {
                var bt = spec.Type;
                string? short_ = purse.Shortfall(spec.Cost);
                string tip = $"{DescribeBuilding(spec)} Costs {spec.Cost.InWords()} and takes {Turns(spec.BuildTurns)}. {short_}";
                var btn = UiKit.MakeIconButton(IconForBuilding(bt), $"{spec.Name} ({spec.Cost.Treasury}T)", () =>
                {
                    if (_sim.TryQueueBuilding(cs.Def.Id, bt))
                        _onChanged?.Invoke();
                }, 130, 30, 11, false, tip);
                if (bt == BuildingType.AetherSanctum)
                    UiKit.StyleAetherButton(btn);
                btn.Disabled = short_ is not null;
                BindTip(btn, tip);
                bGrid.AddChild(btn);
            }
        }

        // Column 3: City Recruitment Grid
        if (ownedByPlayer)
        {
            var recCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            recCol.AddThemeConstantOverride("separation", 4);
            cols.AddChild(recCol);
            recCol.AddChild(UiKit.MakeLabel("Recruit into Garrison / Nearest Army", 13, UiKit.Veil.Lightened(0.3f), HorizontalAlignment.Left));

            var rGrid = new GridContainer { Columns = 3 };
            rGrid.AddThemeConstantOverride("h_separation", 6);
            rGrid.AddThemeConstantOverride("v_separation", 4);
            recCol.AddChild(rGrid);

            var unitNation = FactionInfo.UnitNationOf(cs.OwnerFaction);
            foreach (var u in UnitRoster.ForNation(unitNation))
            {
                var uid = u.Id;
                var cost = ProvinceManager.UnitCostBundle(u);
                bool canRecruit = _sim.Provinces.CanRecruitAt(cs, u);
                string? short_ = purse.Shortfall(cost);
                string tip = canRecruit ? $"{DescribeUnit(u, cost)} {short_}" : $"{u.Name}: Requires Barracks{(u.IsSupernatural ? " & province Aether Sanctum" : "")} in {cs.Def.Name}.";
                var btn = new Button
                {
                    Text = $"{u.Name} ({cost.Treasury}T)",
                    Icon = IconFactory.GetUnitPortrait(u),
                    CustomMinimumSize = new Vector2(146, 36),
                    FocusMode = FocusModeEnum.None,
                    TooltipText = tip,
                    ExpandIcon = true,
                    Alignment = HorizontalAlignment.Left,
                    Disabled = !canRecruit || short_ is not null,
                };
                btn.AddThemeFontSizeOverride("font_size", 11);
                btn.AddThemeConstantOverride("icon_max_width", 26);
                if (u.IsSupernatural)
                    UiKit.StyleAetherButton(btn);
                else
                    UiKit.StyleButton(btn, accent: false);
                btn.Pressed += () =>
                {
                    Audio.AudioManager.PlayUi(Audio.SoundIds.UiClick);
                    if (_sim.TryQueueCityRecruit(cs.Def.Id, uid))
                        _onChanged?.Invoke();
                };
                BindTip(btn, tip);
                rGrid.AddChild(btn);
            }
        }
    }

    /// <summary>Says what shells have done to the fort, and rebuilds it for a price.</summary>
    private Button FortRepair(CityState cs, bool ownedByPlayer)
    {
        var cost = FortWorks.RepairCost(cs);
        string state = $"Fort {cs.FortDamage * 100f:0}% shelled: fights at Lv{cs.FortLevel} of {cs.BuiltFortLevel}.";
        string text = cs.IsRepairingFort ? "Fort under repair" : ownedByPlayer ? $"Repair Fort ({cost.Treasury}T)" : $"Fort {cs.FortDamage * 100f:0}% shelled";
        string? short_ = GameStateNode.Instance.State.GetResources(_playerAlliance).Shortfall(cost);
        string tip = cs.IsRepairingFort ? $"{state} Crews rebuild {FortWorks.PaidRepairPerTurn * 100f:0}% of it each turn."
            : ownedByPlayer ? $"{state} Pay {cost.InWords()} to rebuild {FortWorks.PaidRepairPerTurn * 100f:0}% a turn. Unpaid, it mends {FortWorks.FreeRepairPerTurn * 100f:0}% a turn. {short_}"
            : state;
        var btn = UiKit.MakeIconButton(UiIconId.Fort, text, () =>
        {
            if (_sim.TryRepairFort(cs.Def.Id)) _onChanged?.Invoke();
        }, 130, 30, 11, true, tip);
        btn.Disabled = !ownedByPlayer || cs.IsRepairingFort || short_ is not null;
        BindTip(btn, tip);
        return btn;
    }

    private void BindTip(Control ctrl, string text)
    {
        if (_hoverCard is not null)
            UiKit.BindHoverTip(ctrl, _hoverCard, text);
    }

    private static string DescribeBuilding(BuildingSpec s)
    {
        if (s.Type == BuildingType.MunitionsPlant)
            return $"{s.Name}: Converts {s.CoalToMunitionsInput} Coal/Steel into +{s.MunitionsOutput} Munitions/turn.";
        if (s.Type == BuildingType.Fortifications)
            return $"{s.Name}: Boosts city defense in battles & +{s.PublicOrderBonus} Public Order.";
        var parts = new List<string>();
        var y = s.PerTurnYield;
        if (y.Treasury > 0) parts.Add($"+{y.Treasury}T");
        if (y.Food > 0) parts.Add($"+{y.Food} Food");
        if (y.CoalSteel > 0) parts.Add($"+{y.CoalSteel} C&S");
        if (y.Manpower > 0) parts.Add($"+{y.Manpower} Manpower");
        if (y.Aether > 0) parts.Add($"+{y.Aether} Aether");
        if (s.PublicOrderBonus > 0) parts.Add($"+{s.PublicOrderBonus} Order");
        return $"{s.Name}: {string.Join(", ", parts)}/turn.";
    }

    private static ProvincialEdict NextEdict(ProvincialEdict e) => (ProvincialEdict)(((int)e + 1) % Enum.GetValues<ProvincialEdict>().Length);

    private static string Turns(int n) => n == 1 ? "1 turn" : $"{n} turns";

    private static string DescribeUnit(UnitDefinition u, ResourceBundle cost)
    {
        string role = u.Has(UnitTrait.Artillery) ? "Artillery battery (long-range HE/Smoke support)"
            : u.Has(UnitTrait.Armored) ? "Armored tank (crushes wire, resists small arms)"
            : u.Has(UnitTrait.ColossusTerror) ? "Supernatural colossus (terrifies & smashes trenches)"
            : u.Has(UnitTrait.TrenchRaiders) ? "Assault raiders (ignores trench cover up close)"
            : u.Has(UnitTrait.Cavalry) ? "Fast flankers (wide maneuvers)"
            : u.IsSupernatural ? "Veil specialist (arcane abilities & high morale)"
            : "Line infantry (steady trench defense & frontline fire)";
        return $"{u.Name}: {role}. Costs {cost.InWords()}.";
    }

    private static UiIconId IconForBuilding(BuildingType t) => t switch
    {
        BuildingType.Barracks => UiIconId.Barracks,
        BuildingType.MunitionsPlant => UiIconId.Factory,
        BuildingType.RailHub => UiIconId.Rail,
        BuildingType.FieldHospital => UiIconId.Hospital,
        BuildingType.CivicPropaganda => UiIconId.Fort,
        BuildingType.Fortifications => UiIconId.Fort,
        BuildingType.AetherSanctum => UiIconId.Sanctum,
        BuildingType.Farmstead => UiIconId.Farm,
        BuildingType.CoalIronMine => UiIconId.Mine,
        BuildingType.SteelMill => UiIconId.Factory,
        BuildingType.Port => UiIconId.Rail,
        _ => UiIconId.Barracks,
    };
}
