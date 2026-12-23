# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 39% (faction gap 2), forest 35% (gap 6), measured 2026-12-22 with trench repair; level-2 fort 34% (gap 1) was measured before that day's rating refit. At equal rating an army with one regiment fewer now wins 28-60%; with two guns it wins 21-41%, and against equal infantry counts two-gun armies win 43-73%. Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: in 120 AI-only runs (auto-resolved) wins are Entente 62, Central 58; the typical end is turn 23 and 33 runs reach 1918. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-22: Shells wear down empty trenches too; a garrison left in peace repairs its own, sappers and Iron Hex twice as fast (`BattleSim.TrenchRepair`, `TrenchWreckage.Mend`). Attackers win 35/39%, as before. Visuals plan done and archived. Check: `--trailer-shot=review-trench`.
- 2026-12-22: Turn flow: news of each turn with clickable lines (`TurnReport`, `TurnReportPanel`), a strip of your armies (`ArmyStrip`), End turn counts who can still march, keys Tab, Enter, Space, F1 (`CampaignScreen.Turn`). Rules unchanged. CAMPAIGN_UI is done and archived.
- 2026-12-22: Battle screen speaks in words: unit and gun cards with portrait, state, men and bars (`BattleUnitCard`, `SquadText`), plain spell prices, mortars and sectors. Rules unchanged. Check: `--trailer-shot=review-battle-ui`. Next: CAMPAIGN_UI step 5.
- 2026-12-22: City signs (fort, unrest, queues) and new army, city and battle panels in words and icons (`ArmyPanelHud`, `ProvincePanelHud.Cards`, `BattleWindow`, `UiParts`). Portraits of all 20 units come from the models (`--bake-portraits`). Rules unchanged. Next: CAMPAIGN_UI step 5.
- 2026-12-22: Map shows who holds what: real 1914 flags, ground tinted blue or red by side, a front line, exact movement area and enemy reach painted on the ground, softer shadows (`MapTerritory`, `MapReachOverlay`). Rules unchanged. Next: city badges, then CAMPAIGN_UI step 4.
