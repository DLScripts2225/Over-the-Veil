# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 42% (faction gap 6), forest 37% (gap 0), measured 2026-12-22 with woods cover; level-2 fort 34% (gap 1) was measured before that day's rating refit. At equal rating an army with one regiment fewer now wins 28-60%; with two guns it wins 21-41%, and against equal infantry counts two-gun armies win 43-73%. Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: in 120 AI-only runs (auto-resolved) wins are Entente 62, Central 58; the typical end is turn 23 and 36 runs reach 1918. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-22: City signs (fort, unrest, queues) and new army, city and battle panels in words and icons (`ArmyPanelHud`, `ProvincePanelHud.Cards`, `BattleWindow`, `UiParts`). Portraits of all 20 units come from the models (`--bake-portraits`). Rules unchanged. Next: CAMPAIGN_UI step 5.
- 2026-12-22: Map shows who holds what: real 1914 flags, ground tinted blue or red by side, a front line, exact movement area and enemy reach painted on the ground, softer shadows (`MapTerritory`, `MapReachOverlay`). Rules unchanged. Next: city badges, then CAMPAIGN_UI step 4.
- 2026-12-22: Campaign screen shows real odds, prices, edicts and what is missing (`CampaignSim.Advice`, `EdictCatalog`). Army markers grow with regiments, with a strength plate (`ArmySize`, `ArmyPlate`). Rules same, 62/58. Tests 269/269. Next: CAMPAIGN_UI step 3.
- 2026-12-22: Shelled forts stay weaker on the campaign map (`FortWorks`): lower level, ruined city model, 10% a turn free or 50% paid repair, saved. 120 AI campaigns still end 62/58. Tests 255/255. Check: `--trailer-shot=review-campaign-ui`. Next: approve `docs/prompts/CAMPAIGN_UI.md`.
- 2026-12-22: Each spell has its own look (`SpellEffect`, `SpellLook`), stronger warm sun. A collapsing pillbox buries 70%, survivors dig out for 5 s. Attackers win 34.6/38.9%. Check: `--trailer-shot=review-spells`. Tests 244/244, 73/63 fps. Next: film battles again, then damage carry-over.
