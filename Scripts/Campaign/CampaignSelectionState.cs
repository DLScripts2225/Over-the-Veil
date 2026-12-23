namespace OverTheVeil.Campaign;

using OverTheVeil.Core;

public enum ArmyClickResult { None, SelectedFriendly, InspectedEnemy }

public enum EscapeAction { CloseModal, ClearSelection, OpenPauseMenu }

/// <summary>
/// Pure-C# campaign selection state machine:
/// enforces RTS left-click select/deselect only (never move) and layered Esc behavior.
/// </summary>
public sealed class CampaignSelectionState
{
    public string? SelectedArmyId { get; private set; }
    public string? SelectedCityId { get; private set; }

    public ArmyClickResult LeftClickArmy(CampaignSim sim, Alliance playerAlliance, string armyId)
    {
        var army = sim.ArmyById(armyId);
        if (army is null) return ArmyClickResult.None;

        if (army.Owner == playerAlliance)
        {
            SelectedArmyId = army.Id;
            SelectedCityId = null;
            return ArmyClickResult.SelectedFriendly;
        }

        // Enemy army: inspect only, never move or lock selection onto enemy.
        return ArmyClickResult.InspectedEnemy;
    }

    /// <summary>The player's next army that can still march, or simply the next one when all are spent.</summary>
    public Army? NextArmy(CampaignSim sim, Alliance playerAlliance)
    {
        var all = sim.ArmiesOf(playerAlliance).ToList();
        if (all.Count == 0) return null;
        int from = all.FindIndex(a => a.Id == SelectedArmyId);
        var inTurn = Enumerable.Range(1, all.Count).Select(i => all[(from + i + all.Count) % all.Count]).ToList();
        return inTurn.FirstOrDefault(a => a.CanMove) ?? inTurn[0];
    }

    public void LeftClickCity(string cityId)
    {
        SelectedArmyId = null;
        SelectedCityId = cityId;
    }

    public void LeftClickEmptyTerrain()
    {
        SelectedArmyId = null;
        SelectedCityId = null;
    }

    public void CloseCityPanel() => SelectedCityId = null;

    public void ClearAll()
    {
        SelectedArmyId = null;
        SelectedCityId = null;
    }

    public void Validate(CampaignSim sim)
    {
        if (SelectedArmyId is not null && sim.ArmyById(SelectedArmyId) is null)
            SelectedArmyId = null;
    }

    public Army? GetOrderableArmy(CampaignSim sim, Alliance playerAlliance)
    {
        if (SelectedArmyId is null) return null;
        var army = sim.ArmyById(SelectedArmyId);
        return army is not null && army.Owner == playerAlliance ? army : null;
    }

    public EscapeAction HandleEscape(bool anyModalOpen)
    {
        if (anyModalOpen) return EscapeAction.CloseModal;
        if (SelectedArmyId is not null || SelectedCityId is not null)
        {
            ClearAll();
            return EscapeAction.ClearSelection;
        }
        return EscapeAction.OpenPauseMenu;
    }
}
