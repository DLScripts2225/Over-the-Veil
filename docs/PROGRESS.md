# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps (measured 2026-12-23): Templars win about 64% at equal rating, Vickers 38%, a single Golem 70%. Evenly thinned armies at 0.8 strength are shown odds 5-15 points too low. Details: phase 4 notes in `docs/GAME_REVIEW_AUDIT.md`. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: 70 AI-only runs (auto-resolved, second armies joining) end Entente 28, Central 42, on average on turn 20; 5 reach turn 60. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-23: Bigger attacks: a second army within 7 units joins, 12 regiments in all, 4 as reserves (`AttackSupport`); the campaign AI does it too. Odds refitted (6,000+ battles) and now count the defender's size. Even odds need 1.06 times the strength, 1.21 at fort 4. Next: play it.
- 2026-12-23: Flanking (`BattleSim.Flanking`, `AiFlanking`): men in a trench under frontal fire cannot turn, fire along a trench halves its cover, the AI sends a squad round and shoots flankers first. Shown in badge, order hint, manual. Attackers at equal strength fell from 48% to about 38%.
- 2026-12-23: Smoke cut to one grenade, 7 m, 12 s: used at every chance it was worth 13 points of win rate, now about 7. Odds refitted (6,160 battles, `AutoResolve`), within 4 points on other maps. Even odds need 1.01 times the strength, 1.12 at fort 4. Next: flanking, bigger attacks.
- 2026-12-23: Attacking infantry throws smoke grenades (G; `BattleSim.SquadSmoke`), Shift+right-click advances and engages, each order has its own marker (`OrderMarks`), enemies are easier to click from afar. Tests pass. Next: play it.
- 2026-12-23: Orders reworked (`OrderPlanner`): lines show the real route, the cursor shows the order and cover % first, squads lie and kneel round shell holes (45% less rifle harm), guns fire only after a fire button. Tests pass. Next: play it; attackers win large battles 24% (was 33%).
