# War Timeline handoff (Aug 1914 onward)

Status: **implemented 2026-12-21**. Line numbers are from commit `c9eda92`, before the change. `Tests.csproj` needed no edit because it already includes all of `Scripts/Core`.

## Goal
Give every campaign turn a historical date, tell every battle its year, and extend the campaign from 40 to 60 turns. No save format change and no `.tscn` change.

The setting is semi-realistic: the war may run past November 1918, so the calendar has no end date.

## How turns work today
- `GameState.Turn` is 0 before a campaign and 1 at the start. `CampaignSim.EndTurn()` raises it by 1.
- `CampaignSim.MaxTurns = 40`. The campaign ends on *arriving* at turn 40, so turn 39 is the last turn with player orders.
- The turn is shown in `CampaignScreen.cs` at line 600 (top-bar badge) and line 754 (end-of-campaign window).
- `CampaignPersistence` saves the plain `Turn` number (`Version: 4`) and restores it without a range check.
- `BattleSetup` carries no turn or date.

## Turn-to-month math
The historical war, August 1914 to November 1918, is 52 months: 51 steps over the 39 turn steps from turn 1 to turn 40. Later turns continue at the same pace.

```
turn       = max(1, turn)
monthIndex = (turn - 1) * 51 / 39    // integer division, use long; 0 = Aug 1914, 51 = Nov 1918
absolute   = 7 + monthIndex          // 7 = August, counting January as 0
year       = 1914 + absolute / 12
month      = absolute % 12 + 1       // 1..12
```

The pace is fixed in `WarCalendar` (`HistoricalEndTurn = 40`) and does **not** follow `CampaignSim.MaxTurns`. Raising `MaxTurns` to 60 therefore adds 1919 and 1920 instead of squeezing more turns into 1914–1918.

Expected result:

| Year | Turns | Dates, in turn order |
|---|---|---|
| 1914 | 1–4 | Aug, Sep, Oct, Nov |
| 1915 | 5–13 | Jan, Feb, Mar, May, Jun, Jul, Sep, Oct, Nov |
| 1916 | 14–23 | Jan, Feb, Mar, Apr, Jun, Jul, Aug, Oct, Nov, Dec |
| 1917 | 24–32 | Feb, Mar, Apr, Jun, Jul, Aug, Sep, Nov, Dec |
| 1918 | 33–41 | Jan, Mar, Apr, May, Jul, Aug, Sep, Nov, Dec |
| 1919 | 42–50 | Jan, Feb, Apr, May, Jun, Aug, Sep, Oct, Dec |
| 1920 | 51–59 | Jan, Feb, Apr, May, Jun, Jul, Sep, Oct, Nov |
| 1921 | 60 | Jan |

Turn 21 is Oct 1916, turn 39 is Sep 1918 and turn 40 is Nov 1918. With 60 turns, the last turn with player orders (59) is Nov 1920 and the results screen (60) is Jan 1921.

**Out of range:** turn 0 or below gives Aug 1914. There is no upper limit.

## Changes

### 1. New `Scripts/Core/WarCalendar.cs`
Pure C#, namespace `OverTheVeil.Core`, no `Godot.*`.
- `enum WarPhase { EarlyWar, Stalemate, Attrition, Crisis, LateWar }`: one per year, 1914 to 1918. `LateWar` also covers every later year.
- `readonly record struct WarDate(int Month, int Year)` with `WarYear` (same as `Year`), `Phase`, and `Label` such as `"Oct 1916"`.
- `static class WarCalendar` with `HistoricalEndTurn = 40`, `FromTurn(int turn)` and `PhaseOf(int year)`. Years before 1914 count as `EarlyWar`.
- Take month names from a fixed English array, not from the system culture.

### 2. `Scripts/Core/BattleHandoff.cs`
Add `int WarYear = 1914, string DateLabel = ""` at the **end** of the `BattleSetup` parameters, after `Rules`. Existing calls then compile unchanged. An empty label means "show no date".

### 3. `Scripts/Campaign/CampaignSim.cs`
In `CreateBattleSetup()` (line 421), get `WarCalendar.FromTurn(_state.Turn)` and pass `WarYear:` and `DateLabel:`.

### 4. `Scripts/Campaign/CampaignScreen.cs`
- Line 600: `{nation} • Turn 1 • Aug 1914 • VP …`
- Line 754: for example `Turns Elapsed: 60 (Jan 1921)`

### 5. `Scripts/Battle/BattleScreen.HudBuild.cs`
After `row.AddChild(_topLabel);` (line 62), and only if `_sim.Setup.DateLabel` is not empty, add a small muted label (about size 11, faded parchment) to `row`. The date never changes during a battle, so it needs no field and no per-frame update. Leave `_topLabel.Text` in `BattleScreen.HudUpdate.cs` (line 58) and `BattleScreen.cs` alone.

### 6. Campaign length: 40 to 60 turns
Do this as its own commit after the calendar works, so it can be tuned or undone separately.
- `Scripts/Campaign/CampaignSim.cs` line 20: `MaxTurns = 60`. The end check (line 602) already uses the constant.
- `Scripts/UI/FieldManualModal.cs` line 65: the help text says "lead after 40 turns". Build it from `CampaignSim.MaxTurns` so it cannot go out of date.
- The same help line says "Hold 20 cities" wins, but the code checks 40 victory points, 3 enemy capitals or total elimination. Correct the text while you are there.
- Do not confuse the two 40s: `VictoryPointsRequired = 40` (line 17) stays at 40.
- Saves: campaigns still in progress simply gain 20 turns. Campaigns that already ended at turn 40 stay ended, because `IsCampaignOver` and `Winner` are saved.
- Leave the other turn-based rules alone (economy changes at turns 6 and 8, AI army cap at turn 12). They are tied to the early war, not to campaign length.
- Balance was set for 40 turns. Check whether campaigns now end too early by outright victory, and whether resources or armies pile up after turn 40. `Tests/CampaignBalanceTests.cs` plays at most 8 turns, so it will not catch late-game problems: use AI-only runs to turn 60 with fixed seeds, if the simulation allows it. Report the findings; do not retune values without the user's approval.

### 7. Tests
List `WarCalendar.cs` in `Tests/OverTheVeil.Tests.csproj` and add `Tests/WarCalendarTests.cs`.

**Do not change:** `CampaignPersistence.cs`, `GameState.cs`, any `.tscn` file, or any balance value other than `MaxTurns`. `WarYear` is information only for now.

## Unit tests
- Turns 1–60 match the table above.
- Each turn moves the date forward by 1 or 2 months, checked through turn 100.
- Turns -5 and 0 give Aug 1914; turn 41 gives Dec 1918, 42 gives Jan 1919, 51 gives Jan 1920 and 60 gives Jan 1921.
- `int.MaxValue` does not overflow or crash.
- With no outright winner, the campaign continues at turns 40 and 59 and ends at turn 60.
- A version 4 save in progress at turn 39 loads and can be played past turn 40; a save that ended at turn 40 stays ended with the same winner.
- Each year gives the right phase; 1919 and later give `LateWar`.
- Labels stay English under a non-English culture.
- A `BattleSetup` built without the new fields has `WarYear` 1914 and an empty label.
- `CreateBattleSetup()` on turn 21 gives 1916 and `"Oct 1916"`.
- Saving and loading on turn 21 gives the same date. The JSON is still version 4 with no date field.

## Done when
1. `dotnet build --nologo -v q` passes.
2. `dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q --filter FullyQualifiedName~WarCalendarTests` passes, then the full suite once.
3. The headless smoke run is clean.
4. Screenshots of the campaign and a campaign battle look right. The top bar is already full: check that the longer badge does not push End Turn off screen.
5. Full-length campaign runs have been checked for balance after turn 40, and the findings reported.
6. A battle started without a campaign shows no date and logs no errors.
7. `docs/PROGRESS.md` has its entry, this file has moved to `docs/archive/`, and the work is committed.

## Balance findings (60 turns)
Measured with a throwaway harness (not in the repo): auto-resolved battles, 60 seeds per row, with the campaign AI also playing the player's side. The AI does not play like a person, so treat this as a warning, not a verdict. No values were changed.

| Setup | Ended before turn 60 | Reached turn 60 | Entente wins | Central wins | Winner differs from the 40-turn rule |
|---|---|---|---|---|---|
| Both AI, Entente moves first | 1 | 59 | 5 | 55 | 3 |
| Both AI, Central moves first | 1 | 59 | 4 | 56 | 0 |
| Player passive (either side) | 60 | 0 | the active side wins every run, median turn 12 | | 0 |

- **Stalemate:** in games that reach turn 60, average captured victory points barely move from turn 40 to 60 (Central 13 to 14 and 11 to 12; Entente 1 to 2 and 2 to 2).
- **Central Powers bias:** already present at turn 40, so not caused by the extension.
- **Stockpiles:** from turn 40 to 60 manpower grows from about 20,000 to 34,000-41,000, and food and munitions also grow by about 40-80%.
