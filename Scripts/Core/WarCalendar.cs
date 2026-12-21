namespace OverTheVeil.Core;

/// <summary>Mood of the war, one phase per historical year. LateWar also covers every year after 1918.</summary>
public enum WarPhase { EarlyWar, Stalemate, Attrition, Crisis, LateWar }

/// <summary>A campaign month. Month runs from 1 (January) to 12 (December).</summary>
public readonly record struct WarDate(int Month, int Year)
{
    // Fixed English names, so labels do not change with the system language.
    private static readonly string[] MonthNames =
        { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

    public int WarYear => Year;
    public WarPhase Phase => WarCalendar.PhaseOf(Year);
    public string Label => FormattableString.Invariant($"{MonthNames[Math.Clamp(Month, 1, 12) - 1]} {Year}");
}

/// <summary>
/// Maps campaign turns to dates: turn 1 is August 1914 and turn 40 is November 1918.
/// Later turns continue at the same pace. The pace does not depend on the campaign's turn limit.
/// </summary>
public static class WarCalendar
{
    public const int StartYear = 1914;
    public const int HistoricalEndTurn = 40;

    private const int StartMonthIndex = 7;       // August, counting January as 0
    private const int HistoricalMonthSteps = 51; // August 1914 to November 1918

    /// <summary>Date of a turn. Turns below 1 give August 1914; there is no upper limit.</summary>
    public static WarDate FromTurn(int turn)
    {
        long turnSteps = Math.Max(1, turn) - 1;
        long months = StartMonthIndex + turnSteps * HistoricalMonthSteps / (HistoricalEndTurn - 1);
        return new WarDate((int)(months % 12) + 1, StartYear + (int)(months / 12));
    }

    public static WarPhase PhaseOf(int year) => year switch
    {
        <= 1914 => WarPhase.EarlyWar,
        1915 => WarPhase.Stalemate,
        1916 => WarPhase.Attrition,
        1917 => WarPhase.Crisis,
        _ => WarPhase.LateWar,
    };
}
