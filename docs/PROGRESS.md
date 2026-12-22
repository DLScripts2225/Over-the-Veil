# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 42% (faction gap 6), forest 37% (gap 0), measured 2026-12-22 with woods cover; level-2 fort 34% (gap 1) was measured before that day's rating refit. At equal rating an army with one regiment fewer now wins 28-60%; with two guns it wins 21-41%, and against equal infantry counts two-gun armies win 43-73%. Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: in 120 AI-only runs (auto-resolved) wins are Entente 62, Central 58; the typical end is turn 23 and 36 runs reach 1918. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-22: Trees are baked and part of the rules: shells topple them, and 3+ standing trees within 5 m give -15% rifle damage (`BattleSim.Trees`, `TreeView`). Balance unchanged within noise. Check: `--trailer-shot=review-trees`. Tests 229/229, 68/60 fps. Next: wire (step 4).
- 2026-12-22: Trenches visibly break: bags scatter, walls lean and splinter, blown-in stretches fill with earth (`TrenchWreckage`, no balance change). Baked trench kit replaces plain bags and boards. Check with `--trailer-shot=review-trench`. Tests 225/225, 66/75 fps. Next: trees (step 3).
- 2026-12-22: Ground uses four baked tiles (mud, trampled earth, rubble, dead grass) blended by height; noise tears in mud and water fixed; ripples only in puddles. Tests 225/225, 79/62 fps. Next: visible trench damage and trench kit (step 2 of `VISUALS_AND_DESTRUCTION.md`).
- 2026-12-22: Every unit is now a human or baked model (all infantry, cavalry, guns with crews, Vickers, tank, Golem). Ordered barrages now recoil the guns; ruins are rubble. Trailer reshot. Tests 225/225, 65/58 fps. Next: `docs/prompts/VISUALS_AND_DESTRUCTION.md`.
- 2026-12-22: German line infantry is a human model (`soldiers/landser.py`); French and German line infantry have three faces each. Torn hands when starting to walk fixed; battlefield light raised. Tests 225/225, 68 fps. Next: Tommy and other infantry, Mud-Dead, trailer reshoot.
