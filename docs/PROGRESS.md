# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 49% (faction gap 4), forest 44% (gap 1), level-2 fort 34% (gap 1). Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: in 120 AI-only runs (auto-resolved) wins are Entente 52, Central 68; the typical end is turn 25 and 49 runs reach 1918. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-21: Guns after an army's strongest count half (`Army.CombinedStrength`). Tests 216/216. 120 AI-only campaigns: 52/68, median end turn 25. Next: in 1918, small two-gun armies still win only 21-28% of even fights; ratings also ignore regiment count.
- 2026-12-21: Gun ratings rise from 1916 (`Regiment.StrengthIn(year)`) in odds card, auto-resolve, campaign AI and playtests. Tests 215/215. 120 AI-only campaigns: 55/65, median end turn 25.
- 2026-12-21: Attacking AI guns now shell the sector their infantry is assaulting. Tests 211/211. Attackers win 45% in 1914, 56% in 1918; artillery-heavy 18% and 50%.
- 2026-12-21: Artillery accuracy by war year (`Battle/ArtilleryDispersion`): elliptical scatter, zeroing-in, near-miss suppression, matching reticles; playtest `--year=`. Tests 210/210. Attackers win 44% in 1914, 45% in 1916, 54% in 1918. Next: artillery-heavy attackers win only 12% in 1914.
- 2026-12-21: Campaign pacing: victory at 60 VP or 4 capitals (was 40 or 3), one more regiment in every garrison, regiments regain at most 1/3 strength per turn. Tests 194/194. Next: human playtest; the conquest trailer shot may no longer reach victory in its 20 turns.
