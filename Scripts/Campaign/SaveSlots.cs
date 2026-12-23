namespace OverTheVeil.Campaign;

using System.Text.Json;
using OverTheVeil.Core;

/// <summary>Auto is written by the game; Previous is the autosave of the campaign before this one.</summary>
public enum SaveSlot { Auto, One, Two, Three, Previous }

/// <summary>What a slot holds, for the lists the player chooses from.</summary>
public sealed record SaveInfo(SaveSlot Slot, bool IsReadable, Alliance Side, int Turn, DateTime SavedAt);

/// <summary>The saved campaigns in one folder. Slot one keeps the file name from when there was only one save.</summary>
public sealed class SaveSlots(string folder)
{
    public static readonly IReadOnlyList<SaveSlot> Manual = [SaveSlot.One, SaveSlot.Two, SaveSlot.Three];

    private sealed record Header(int Turn, Alliance PlayerAlliance);

    public string PathOf(SaveSlot slot) => Path.Combine(folder, slot switch
    {
        SaveSlot.Auto => "campaign_autosave.json",
        SaveSlot.Previous => "campaign_autosave_previous.json",
        SaveSlot.Two => "campaign_save_2.json",
        SaveSlot.Three => "campaign_save_3.json",
        _ => "campaign_save.json",
    });

    /// <summary>What is in a slot, or null if it is empty.</summary>
    public SaveInfo? Read(SaveSlot slot)
    {
        string path = PathOf(slot);
        if (!File.Exists(path)) return null;
        try
        {
            var saved = File.GetLastWriteTime(path);
            var header = JsonSerializer.Deserialize<Header>(File.ReadAllText(path));
            return new SaveInfo(slot, header is { Turn: > 0 }, header?.PlayerAlliance ?? default, header?.Turn ?? 0, saved);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new SaveInfo(slot, false, default, 0, default);
        }
    }

    public IEnumerable<SaveInfo> All() => Enum.GetValues<SaveSlot>().Select(Read).OfType<SaveInfo>();

    public SaveInfo? Newest() => All().Where(s => s.IsReadable).MaxBy(s => s.SavedAt);

    public void Save(SaveSlot slot, GameState state, CampaignSim sim) => CampaignPersistence.SaveToFile(PathOf(slot), state, sim);

    public CampaignSim Load(SaveSlot slot, GameState state) => CampaignPersistence.LoadFromFile(PathOf(slot), state);

    /// <summary>Call when a new campaign starts: its first autosave would otherwise replace the last campaign's.</summary>
    public void SetAutosaveAside()
    {
        if (File.Exists(PathOf(SaveSlot.Auto))) File.Move(PathOf(SaveSlot.Auto), PathOf(SaveSlot.Previous), overwrite: true);
    }
}
