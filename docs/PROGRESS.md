# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 39% (faction gap 2), forest 35% (gap 6), measured 2026-12-22 with trench repair; level-2 fort 34% (gap 1) was measured before that day's rating refit. At equal rating an army with one regiment fewer now wins 28-60%; with two guns it wins 21-41%, and against equal infantry counts two-gun armies win 43-73%. Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: in 120 AI-only runs (auto-resolved) wins are Entente 62, Central 58; the typical end is turn 23 and 33 runs reach 1918. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-23: Redesigned GitHub Pages as a player-first showcase (`README.md`, `how-to-play.md`, `field-guide.md`, `gallery.md`, `assets/theme.css`, `_sidebar.md`, `_navbar.md`, `zoom-image`) and moved dev docs to `tech/`. No game code changed. Next: audit phase 4.
- 2026-12-23: Overhauled `README.md` from live code (campaign, battle, Aether, 4 nations/8 spells, 20-unit roster, build/export/troubleshooting, playtests, trailer reshoot, Mermaid diagrams) with 5 fresh screenshots in `docs/images/`. Tests 327/327. Next: audit phase 4.
- 2026-12-23: Teaches how to win (audit phase 3): goal first, points on enemy cities (`CampaignSim.VictoryRule`), guide to the first battle (`BattleCoach`), battle Aether shown with a switch, manual reads its numbers from the rules. Tests 327/327. Next: audit phase 4 (spells, outlier units).
- 2026-12-23: One set of battle rules (`BattleRulesConfig`, 27/32 s) and honest odds, refitted (`AutoResolve`), within 5 points for forts 0-4. An army in its city fights beside the garrison (`CityDefence`), the rest in reserve. AI campaigns 219/181. Tests 319/319. Next: audit phase 3.
- 2026-12-23: Safe saves (audit phase 1): autosave, 3 slots (`SaveSlots`), questions before retreat, load and End turn, garrison assaults survive loading, captured cities drop old orders, pillbox crash fixed. Tests 295/295. Next: audit phase 2 (one set of battle rules, garrisons join armies).
