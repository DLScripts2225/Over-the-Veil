# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 49% (faction gap 4), forest 44% (gap 1), level-2 fort 34% (gap 1). Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: in 120 AI-only runs (auto-resolved) wins are Entente 52, Central 68; the typical end is turn 27 and 49 runs reach 1918. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-21: Attacking AI guns now shell the sector their infantry is assaulting. Tests 211/211. Attackers win 45% in 1914, 56% in 1918; artillery-heavy 18% and 50%. Next: `Regiment.Strength` ignores the war year and underrates guns, most of all in 1916-18.
- 2026-12-21: Artillery accuracy by war year (`Battle/ArtilleryDispersion`): elliptical scatter, zeroing-in, near-miss suppression, matching reticles; playtest `--year=`. Tests 210/210. Attackers win 44% in 1914, 45% in 1916, 54% in 1918. Next: artillery-heavy attackers win only 12% in 1914.
- 2026-12-21: Campaign pacing: victory at 60 VP or 4 capitals (was 40 or 3), one more regiment in every garrison, regiments regain at most 1/3 strength per turn. Tests 194/194. Next: human playtest; the conquest trailer shot may no longer reach victory in its 20 turns.
- 2026-12-21: Campaign stalemate fixed: AI armies no longer "assault" their own city. AI uses real battle odds (`CampaignAiOdds`) and sends only the nearest army to a threatened capital. AI-only wins now 57/63, was 9/111. Tests 192/192. Next: slow the campaign down.
- 2026-12-21: War calendar: turns and campaign battles show dates (`Core/WarCalendar`, turn 1 = Aug 1914, 40 = Nov 1918). Campaign now 60 turns. Tests 187/187. Next: campaign AI stalemate and Central Powers bias (see Known gaps).
