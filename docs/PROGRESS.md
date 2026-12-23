# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps (measured 2026-12-23): at equal rating, pairs of heavy guns win under 10%, Revenants, Bosniaks and Iron Hex 64-67%, Mist-Walkers 38%. The combined army pair is lopsided (Entente 16.5%) and supernatural Entente attackers win 78%. Details: phase 4 note in `docs/GAME_REVIEW_AUDIT.md`. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: 500 AI-only runs (auto-resolved) end Entente 268, Central 232, on average on turn 27, and 13% reach the turn limit. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-23: Spells and units rebalanced (audit phase 4): AI values each spell (`SpellJudge`), all worth +8 to +15 points; ratings and odds refitted, tiredness counts. Still off: gun pairs, Revenants, Mist-Walkers, combined armies. Tests 333/333. Next: audit phase 5 (sound and moments).
- 2026-12-23: Added StarJack Interactive branding (logo, favicon, footer), all 20 unit portrait cards, Entente/Central crests, 8 glowing spell cards, and `battlefields.md` showcase to the GitHub Pages site. No game code changed. Next: audit phase 4.
- 2026-12-23: Redesigned GitHub Pages as a player-first showcase (`README.md`, `how-to-play.md`, `field-guide.md`, `gallery.md`, `assets/theme.css`, `_sidebar.md`, `_navbar.md`, `zoom-image`) and moved dev docs to `tech/`. No game code changed. Next: audit phase 4.
- 2026-12-23: Overhauled `README.md` from live code (campaign, battle, Aether, 4 nations/8 spells, 20-unit roster, build/export/troubleshooting, playtests, trailer reshoot, Mermaid diagrams) with 5 fresh screenshots in `docs/images/`. Tests 327/327. Next: audit phase 4.
- 2026-12-23: Teaches how to win (audit phase 3): goal first, points on enemy cities (`CampaignSim.VictoryRule`), guide to the first battle (`BattleCoach`), battle Aether shown with a switch, manual reads its numbers from the rules. Tests 327/327. Next: audit phase 4 (spells, outlier units).
