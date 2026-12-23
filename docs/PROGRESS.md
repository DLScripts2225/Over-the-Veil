# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps (measured 2026-12-23): Templars win about 64% at equal rating, Vickers 38%, a single Golem 70%. Evenly thinned armies at 0.8 strength are shown odds 5-15 points too low. Details: phase 4 notes in `docs/GAME_REVIEW_AUDIT.md`. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: 500 AI-only runs (auto-resolved) end Entente 245, Central 255, on average on turn 20. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-23: Attacking infantry throws smoke grenades (G; `BattleSim.SquadSmoke`), Shift+right-click advances and engages, each order has its own marker (`OrderMarks`), enemies are easier to click from afar. Attackers win 51% (was 42%), small battles 75%. Tests pass. Next: play it, refit odds.
- 2026-12-23: Orders reworked (`OrderPlanner`): lines show the real route, the cursor shows the order and cover % first, squads lie and kneel round shell holes (45% less rifle harm), guns fire only after a fire button. Tests pass. Next: play it; attackers win large battles 24% (was 33%).
- 2026-12-23: Guns no longer die at the start: the AI aims at a battery only after 3 salvos and 20 s of ranging, or from within 20 m (`BattleSim.CounterBattery`); standing guns take 45% less harm. Balance holds. Tests pass. Next: confirm in a played battle.
- 2026-12-23: Performance plan closed: step 3 declined. Opening frame 47 to 37 ms (first smoke cloud and all sounds made while loading). Fixed: a second battle used the first map's ground heights (`TerrainField.LayoutVersion`). Tests 353/353. Next: nothing open here.
- 2026-12-23: Performance steps 1 and 2: the 16v16 battle runs at 43 fps instead of 32, 1% low 33 instead of 23, no cart or crater stalls (`HudMask`, `GroundNoise`, `BattleRehearsal`, lighter soldier shader and shadows). Same battle and picture. Tests 352/352.
