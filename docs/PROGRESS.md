# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 49% (faction gap 4), forest 44% (gap 1), level-2 fort 34% (gap 1). Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-21: Split `BattleSim.cs` into a partial class across 9 files plus `AiTacticalMemory.cs`; then `BattleScreen.cs` into 5 parts. Code moved unchanged; battle screenshots match.
- 2026-12-21: Campaign balance merged: asymmetric economy with blockade and upkeep, 40 VP or 3-capital victory, persistent garrison health, Aether infusion/harvest, two-pass campaign AI. Tests 163/163.
- 2026-12-21: Trench battle balance merged: tested patch, playtester `--suite=balance`, auto-resolve follows the odds card. Plains attackers win 43% (Entente 40, Central 46).
- 2026-12-21: Agent quota pass: short log, `docs/archive/`, `docs/CODEMAP.md`, tighter `AGENTS.md` and `CLAUDE.md`. No game code changed.
- 2026-12-21: Repo cleanup: removed stale scripts, a dead shader and the unused terrain texture loader.
