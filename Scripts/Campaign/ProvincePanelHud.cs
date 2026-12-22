using Godot;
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
                ? $"{DescribeEdict(prov.Edict)} (Click to cycle)"
                : "Provincial Edict: Control every city in this province to enact an edict.";
            var edictBtn = UiKit.MakeButton(
                fullProvince ? $"Edict: {prov.Edict}" : "Edict (Hold Prov)",
                () =>
                {
                    if (!fullProvince) return;
                    var vals = Enum.GetValues<ProvincialEdict>();
                    var next = vals[((int)prov.Edict + 1) % vals.Length];
                    _sim.Provinces.TrySetEdict(prov.Def.Id, next, _playerAlliance);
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
            string tip = canUp
                ? $"{effect} | Upgrade Lv{b.Level + 1}: {spec.Cost.Treasury}T, {spec.Cost.CoalSteel}C&S ({spec.BuildTurns}t)"
                : $"{effect} (Max Lv{spec.MaxLevel})";
            var btn = UiKit.MakeIconButton(IconForBuilding(b.Type), $"{spec.Name} Lv{b.Level}", () =>
            {
                if (_sim.TryQueueBuilding(cs.Def.Id, b.Type))
                    _onChanged?.Invoke();
            }, 130, 30, 11, false, tip);
            btn.Disabled = !canUp;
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
                string tip = $"{DescribeBuilding(spec)} | Cost: {spec.Cost.Treasury}T, {spec.Cost.CoalSteel}C&S ({spec.BuildTurns}t)";
                var btn = UiKit.MakeIconButton(IconForBuilding(bt), $"{spec.Name} ({spec.Cost.Treasury}T)", () =>
                {
                    if (_sim.TryQueueBuilding(cs.Def.Id, bt))
                        _onChanged?.Invoke();
                }, 130, 30, 11, false, tip);
                if (bt == BuildingType.AetherSanctum)
                    UiKit.StyleAetherButton(btn);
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
                string tip = canRecruit ? DescribeUnit(u, cost) : $"{u.Name}: Requires Barracks{(u.IsSupernatural ? " & province Aether Sanctum" : "")} in {cs.Def.Name}.";
                var btn = new Button
                {
                    Text = $"{u.Name} ({cost.Treasury}T)",
                    Icon = IconFactory.GetUnitPortrait(u),
                    CustomMinimumSize = new Vector2(146, 36),
                    FocusMode = FocusModeEnum.None,
                    TooltipText = tip,
                    ExpandIcon = true,
                    Alignment = HorizontalAlignment.Left,
                    Disabled = !canRecruit,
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
        string tip = cs.IsRepairingFort ? $"{state} Crews rebuild {FortWorks.PaidRepairPerTurn * 100f:0}% of it each turn."
            : ownedByPlayer ? $"{state} Pay {cost.Treasury}T, {cost.CoalSteel}C&S to rebuild {FortWorks.PaidRepairPerTurn * 100f:0}% a turn. Unpaid, it mends {FortWorks.FreeRepairPerTurn * 100f:0}% a turn."
            : state;
        var btn = UiKit.MakeIconButton(UiIconId.Fort, text, () =>
        {
            if (_sim.TryRepairFort(cs.Def.Id)) _onChanged?.Invoke();
        }, 130, 30, 11, true, tip);
        btn.Disabled = !ownedByPlayer || cs.IsRepairingFort;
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

    private static string DescribeEdict(ProvincialEdict e) => e switch
    {
        ProvincialEdict.WarBonds => "War Bonds: +90 Treasury/turn.",
        ProvincialEdict.TotalMobilization => "Total Mobilization: +60 Manpower, +25 Munitions/turn.",
        ProvincialEdict.RationingAndHarvest => "Rationing & Harvest: +75 Food/turn, +4 Public Order/turn.",
        ProvincialEdict.VeilSanction => "Veil Sanction: +15 Aether/turn.",
        _ => "No Edict: Standard provincial administration.",
    };

    private static string DescribeUnit(UnitDefinition u, ResourceBundle cost)
    {
        string role = u.Has(UnitTrait.Artillery) ? "Artillery battery (long-range HE/Smoke support)"
            : u.Has(UnitTrait.Armored) ? "Armored tank (crushes wire, resists small arms)"
            : u.Has(UnitTrait.ColossusTerror) ? "Supernatural colossus (terrifies & smashes trenches)"
            : u.Has(UnitTrait.TrenchRaiders) ? "Assault raiders (ignores trench cover up close)"
            : u.Has(UnitTrait.Cavalry) ? "Fast flankers (wide maneuvers)"
            : u.IsSupernatural ? "Veil specialist (arcane abilities & high morale)"
            : "Line infantry (steady trench defense & frontline fire)";
        return $"{u.Name}: {role}. ({cost.Treasury}T, {cost.Manpower}M{(cost.Aether > 0 ? $", {cost.Aether}Ae" : "")})";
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
