# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps (measured 2026-12-23): Templars win about 64% at equal rating, Vickers 38%, a single Golem 70%. Evenly thinned armies at 0.8 strength are shown odds 5-15 points too low. Details: phase 4 notes in `docs/GAME_REVIEW_AUDIT.md`. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: 500 AI-only runs (auto-resolved) end Entente 245, Central 255, on average on turn 20. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-23: Performance steps 1 and 2: the 16v16 battle runs at 43 fps instead of 32, 1% low 33 instead of 23, no cart or crater stalls (`HudMask`, `GroundNoise`, `BattleRehearsal`, lighter soldier shader and shadows). Same battle and picture. Tests 352/352. Next: decide on the shadow trade-offs.
- 2026-12-23: Performance audit of a filmed 16v16 battle: 31.7 fps, 1% low 22.6, limited by the graphics card (soldiers, sun shadows, picture behind the HUD). Added `--capture-perf-battle`. Plan: `docs/PERFORMANCE_PLAN.md`, no fixes made. Tests 351/351. Next: approve the plan.
- 2026-12-23: Sound and moments (audit phase 5): nine event cues, two map themes and a battle track made in code (`Score`), battle result and war ending screens, one settings window kept in `user://settings.cfg`. Tests 351/351. Not heard yet. Audit phases done. Next: new players try the first hour.
- 2026-12-23: Balance outliers fixed: batteries bring an infantry escort (`BattleSim.GunCover`), units have a defence value, ratings and odds refitted. No army pair over 75%, 18 of 20 units at 40-60%, AI campaigns 245/255. Tests 334/334. Next: audit phase 5 (sound and moments).
- 2026-12-23: Spells and units rebalanced (audit phase 4): AI values each spell (`SpellJudge`), all worth +8 to +15 points; ratings and odds refitted, tiredness counts. Still off: gun pairs, Revenants, Mist-Walkers, combined armies. Tests 333/333. Next: audit phase 5 (sound and moments).
