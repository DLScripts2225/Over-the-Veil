using System.Globalization;
using OverTheVeil.Campaign;
using OverTheVeil.Core;

namespace OverTheVeil.UI;

/// <summary>The list of saved campaigns, to save into or to load from.</summary>
public partial class SaveSlotsModal : ModalCard
{
    /// <summary>Shows the three slots the player can write to. The callback gets what the slot held before, or null.</summary>
    public void OpenToSave(SaveSlots saves, Action<SaveSlot, SaveInfo?> chosen)
    {
        Begin("SAVE CAMPAIGN");
        foreach (var slot in SaveSlots.Manual)
        {
            var held = saves.Read(slot);
            AddButton($"{SlotName(slot)}: {(held is null ? "empty" : Describe(held))}", () => { Close(); chosen(slot, held); });
        }
        End();
    }

    public void OpenToLoad(SaveSlots saves, Action<SaveInfo> chosen)
    {
        Begin("LOAD CAMPAIGN");
        var all = saves.All().ToList();
        if (all.Count == 0) AddText("There is no saved campaign yet.");
        foreach (var save in all)
            AddButton($"{SlotName(save.Slot)}: {Describe(save)}", () => { Close(); chosen(save); }, enabled: save.IsReadable);
        End();
    }

    private void Begin(string title)
    {
        Clear();
        Box.AddChild(UiKit.MakeLabel(title, 22, UiKit.Parchment));
    }

    private void End()
    {
        AddButton("Cancel", Close);
        Appear();
    }

    public static string SlotName(SaveSlot slot) => slot switch
    {
        SaveSlot.Auto => "Autosave",
        SaveSlot.Previous => "Autosave, last campaign",
        _ => $"Slot {(int)slot}",
    };

    public static string Describe(SaveInfo save) => save.IsReadable
        ? $"{NationInfo.DisplayName(save.Side)}, turn {save.Turn} ({save.SavedAt.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture)})"
        : "damaged, cannot be read";
}
