# Progress

Current phase: **All 4 prototype phases complete** (asset pipeline ready). `battle-balance` is merged into `main`. Full history: `docs/archive/PROGRESS_LOG.md` (do not read unless asked).

Known gaps: none against the battle brief. At equal strength (`--match-power=1 --seed=77`) plains attackers win 49% (faction gap 4), forest 44% (gap 1), level-2 fort 34% (gap 1). Those three were measured before the 2026-12-22 rating refit. At equal rating an army with one regiment fewer now wins 28-60%; with two guns it wins 21-41%, and against equal infantry counts two-gun armies win 43-73%. Win rates still vary by army pair. Compare balance runs only with `--match-power=1`; without it the preset armies differ in strength. Campaign: in 120 AI-only runs (auto-resolved) wins are Entente 62, Central 58; the typical end is turn 23 and 36 runs reach 1918. Not yet confirmed by human play.

## Log
<!-- Newest first. Keep 5 entries, max 300 characters each: what changed, what's next. -->
- 2026-12-22: German line infantry is a human model (`soldiers/landser.py`); French and German line infantry have three faces each. Torn hands when starting to walk fixed; battlefield light raised. Tests 225/225, 68 fps. Next: Tommy and other infantry, Mud-Dead, trailer reshoot.
- 2026-12-22: French Poilu is a human model with motion capture (`SkinnedSoldiers`). Infantry halted in the open goes prone or kneels: -20% rifle, -15% shell damage. Tests 225/225, attacker wins unchanged. Next: other infantry with varied faces, Mud-Dead, trailer reshoot.
- 2026-12-22: Mark IV rolls off its own fire trench before halting to fire; tracks rebuilt as a rolling loop (`MarkIvTrack`). Tests 219/219. All-out attacks with a tank win a little less (204 to 177 of 400). Next: realistic soldiers (Blender, Mixamo), then reshoot the trailer.
- 2026-12-22: Trailer rewritten and reshot (78 s): new script, ground-level `TrailerCamera`, dusk grade, whistle cue, no HUD on hero shots. Tests 218/218. Next: human listen to the narration and mix; all eight spells look alike (purple haze) on film.
- 2026-12-22: Guns after the strongest count a tenth (`ExtraGunShare` 0.5 to 0.1); gun worths refitted. Tests 218/218. 120 AI-only campaigns: 62/58, median end turn 23. Next: decide whether the odds card should be steeper (real battles are more one-sided, but it shortens campaigns).
