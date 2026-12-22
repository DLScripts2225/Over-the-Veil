using Godot;
using OverTheVeil.Core;
using OverTheVeil.UI;

namespace OverTheVeil.Campaign;

// The columns of the city panel: buildings, construction, recruiting, and what is on the way.
public partial class ProvincePanelHud
{
    private const float BuildingWidth = 176f, BuildWidth = 164f, UnitWidth = 210f, CardHeight = 42f, QueueWidth = 190f;

    private Control BuildingsColumn(bool owned)
    {
        var grid = UiParts.Grid(2);
        foreach (var building in _city.Buildings) grid.AddChild(BuildingCard(building, owned));
        if (owned && _city.FortDamage >= FortWorks.WorthRepairing && _city.BuiltFortLevel > 0) grid.AddChild(FortRepairCard());
        int free = _city.MaxSlots - _city.Buildings.Count - (owned ? _city.BuildQueue.Count : 0); // an upgrade needs a site for its builders too
        string slots = free <= 0 ? "Buildings" : free == 1 ? "Buildings, 1 free site" : $"Buildings, {free} free sites";
        return UiParts.Column(5, UiParts.Heading(slots), grid);
    }

    private Control BuildingCard(BuildingInstance building, bool owned)
    {
        var spec = BuildingCatalog.Get(building.Type);
        bool top = building.Level >= spec.MaxLevel, queued = owned && _city.BuildQueue.Any(q => q.Type == building.Type);
        var cost = ProvinceManager.BuildCost(_city, building.Type);
        string? shortfall = _purse.Shortfall(cost);
        Control below = !owned || top || queued
            ? UiParts.Text(!owned ? $"Level {building.Level}" : top ? "Highest level" : $"Level {building.Level + 1} on the way", 12, UiParts.Quiet)
            : UiParts.Row(4, UiParts.Text("↑", 13, UiParts.Good, bold: true), UiParts.Price(cost, _purse));
        string tip = Describe(spec) + (!owned ? "" : top ? " Highest level." : queued ? $" Level {building.Level + 1} is being built."
            : $" Click for level {building.Level + 1}: {cost.InWords()}, ready in {Turns(spec.BuildTurns)}. {shortfall}");
        var card = BuildCard(building.Type, spec.Name, below, BuildingWidth, owned && !top && !queued && shortfall is null, tip, level: building.Level);
        return card;
    }

    private Button BuildCard(BuildingType type, string name, Control below, float width, bool enabled, string tip, int level = 0)
    {
        var title = UiParts.Row(5, UiParts.Wide(UiParts.Text(name, 13, bold: true)));
        if (level > 0) title.AddChild(UiParts.Text(new string('I', level), 13, WarRoomTheme.BrassBright, bold: true));
        var text = UiParts.Wide(UiParts.Column(0, title, below));
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return Tipped(UiParts.Card(UiParts.Row(7, UiParts.Icon(IconForBuilding(type), 22f), text), width, CardHeight, enabled, () =>
        {
            if (_sim.TryQueueBuilding(_city.Def.Id, type)) _onChanged?.Invoke();
        }, aether: type == BuildingType.AetherSanctum), tip);
    }

    /// <summary>Rebuilds a shelled fort for a price.</summary>
    private Control FortRepairCard()
    {
        var cost = FortWorks.RepairCost(_city);
        string? shortfall = _purse.Shortfall(cost);
        Control below = _city.IsRepairingFort ? UiParts.Text("Crews at work", 12, UiParts.Fair) : UiParts.Price(cost, _purse);
        string tip = $"Shells have knocked down {_city.FortDamage * 100f:0}% of the fort. "
            + (_city.IsRepairingFort ? $"Crews rebuild {FortWorks.PaidRepairPerTurn * 100f:0}% of it each turn."
                : $"Pay {cost.InWords()} to rebuild {FortWorks.PaidRepairPerTurn * 100f:0}% a turn. Unpaid, it mends {FortWorks.FreeRepairPerTurn * 100f:0}% a turn. {shortfall}");
        var text = UiParts.Wide(UiParts.Column(0, UiParts.Text("Repair the fort", 13, bold: true), below));
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return Tipped(UiParts.Card(UiParts.Row(7, UiParts.Icon(UiIconId.Hammer, 22f), text), BuildingWidth, CardHeight, !_city.IsRepairingFort && shortfall is null, () =>
        {
            if (_sim.TryRepairFort(_city.Def.Id)) _onChanged?.Invoke();
        }, accent: true), tip);
    }

    private Control ConstructionColumn()
    {
        var grid = UiParts.Grid(3);
        if (_city.Buildings.Count + _city.BuildQueue.Count < _city.MaxSlots)
            foreach (var spec in BuildingCatalog.All.Values.Where(s => ProvinceManager.CanConstructAt(_city, s.Type)
                         && _city.Buildings.All(b => b.Type != s.Type) && _city.BuildQueue.All(q => q.Type != s.Type)))
            {
                string? shortfall = _purse.Shortfall(spec.Cost);
                grid.AddChild(BuildCard(spec.Type, spec.Name, UiParts.Price(spec.Cost, _purse), BuildWidth, shortfall is null,
                    $"{Describe(spec)} Costs {spec.Cost.InWords()}, ready in {Turns(spec.BuildTurns)}. {shortfall}"));
            }
        if (grid.GetChildCount() > 0) return UiParts.Column(5, UiParts.Heading("Build"), grid);
        grid.Free();
        return UiParts.Column(5, UiParts.Heading("Build"), UiParts.Text("No free site now.", 13, UiParts.Quiet));
    }

    private Control RecruitColumn()
    {
        var grid = UiParts.Grid(2);
        foreach (var unit in UnitRoster.ForNation(FactionInfo.UnitNationOf(_city.OwnerFaction)))
        {
            var cost = ProvinceManager.UnitCostBundle(unit);
            bool possible = _sim.Provinces.CanRecruitAt(_city, unit);
            string? shortfall = _purse.Shortfall(cost);
            string needs = unit.IsSupernatural && !_sim.Provinces.ProvinceHasSanctum(_city.Def.ProvinceId, _city.OwnerAlliance) ? "Needs an Aether Sanctum" : "Needs a Barracks";
            Control below = possible ? UiParts.Price(cost, _purse, brief: true) : UiParts.Text(needs, 12, UiParts.Fair);
            var text = UiParts.Wide(UiParts.Column(0, UiParts.Text(unit.Name, 13, bold: true), below));
            text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            grid.AddChild(Tipped(UiParts.Card(UiParts.Row(7, UiParts.Portrait(unit, 34f), text), UnitWidth, CardHeight, possible && shortfall is null, () =>
            {
                if (_sim.TryQueueCityRecruit(_city.Def.Id, unit.Id)) _onChanged?.Invoke();
            }, aether: unit.IsSupernatural), $"{UnitText.Describe(unit)} {(possible ? $"Costs {cost.InWords()}. {shortfall}" : needs + (unit.IsSupernatural ? " in the province." : " in this city."))}"));
        }
        return UiParts.Column(5, UiParts.Heading($"Recruit, {(_city.RecruitCapacityPerTurn == 1 ? "1 regiment" : $"{_city.RecruitCapacityPerTurn} regiments")} a turn"), grid);
    }

    /// <summary>What was paid for and when it arrives. Buildings go up one after the other, so each adds to the wait of the next.</summary>
    private Control QueueColumn()
    {
        const int shown = 5;
        var items = new List<(TextureRect Picture, string Name, int Turns)>();
        int wait = 0;
        foreach (var item in _city.BuildQueue)
            items.Add((UiParts.Icon(IconForBuilding(item.Type), 20f), BuildingCatalog.Get(item.Type).Name, wait += Math.Max(1, item.TurnsRemaining)));
        for (int i = 0; i < _city.RecruitQueue.Count; i++)
        {
            var unit = UnitRoster.Get(_city.RecruitQueue[i].UnitId);
            items.Add((UiParts.Portrait(unit, 22f), unit.Name, i / _city.RecruitCapacityPerTurn + Math.Max(1, _city.RecruitQueue[i].TurnsRemaining)));
        }
        var column = UiParts.Column(4, UiParts.Heading("On the way"));
        UiParts.Wide(column).CustomMinimumSize = new Vector2(QueueWidth, 0f);
        if (items.Count == 0) column.AddChild(UiParts.Text("Nothing is being built\nor recruited here.", 13, UiParts.Quiet));
        int fits = items.Count > shown ? shown - 1 : shown;
        foreach (var (picture, name, turns) in items.Take(fits))
        {
            var label = UiParts.Text(name, 13);
            label.CustomMinimumSize = new Vector2(134f, 0f);
            column.AddChild(UiParts.Row(7, picture, label, UiParts.Text(turns == 1 ? "next turn" : $"in {turns} turns", 12, UiParts.Fair)));
        }
        if (items.Count > fits) column.AddChild(UiParts.Text($"and {items.Count - fits} more", 12, UiParts.Quiet));
        return column;
    }

    private static string Turns(int n) => n == 1 ? "1 turn" : $"{n} turns";

    private static string Describe(BuildingSpec s)
    {
        if (s.Type == BuildingType.MunitionsPlant) return $"{s.Name}: turns {s.CoalToMunitionsInput} Coal & Steel into {s.MunitionsOutput} Munitions each turn.";
        if (s.Type == BuildingType.Fortifications) return $"{s.Name}: raises the fort by a level and adds {s.PublicOrderBonus} Public Order a turn.";
        var gains = s.PerTurnYield.Parts().Where(p => p.Amount != 0).Select(p => $"{p.Amount:+0;-0} {p.Name}").ToList();
        if (s.PublicOrderBonus > 0) gains.Add($"+{s.PublicOrderBonus} Public Order");
        return $"{s.Name}: {string.Join(", ", gains)} a turn for each level.";
    }

    private static UiIconId IconForBuilding(BuildingType t) => t switch
    {
        BuildingType.Barracks => UiIconId.Barracks,
        BuildingType.MunitionsPlant or BuildingType.SteelMill => UiIconId.Factory,
        BuildingType.RailHub => UiIconId.Rail,
        BuildingType.FieldHospital => UiIconId.Hospital,
        BuildingType.CivicPropaganda => UiIconId.Treasury,
        BuildingType.Fortifications => UiIconId.Fort,
        BuildingType.AetherSanctum => UiIconId.Sanctum,
        BuildingType.Farmstead => UiIconId.Farm,
        BuildingType.CoalIronMine => UiIconId.Mine,
        BuildingType.Port => UiIconId.River,
        _ => UiIconId.Barracks,
    };
}
