# Phase 3 — Tactical Trench Battle Core

Read: `docs/PROGRESS.md`, DESIGN §2, §4, §5. ROSTER only for trait lookups.

Build:
1. `Scripts/Battle/BattleSim.cs` (pure) — squads, positions, orders, fixed-step tick, pause/1x/2x.
2. Combat: ranged volleys (range, armor vs AP), trench cover bonus, suppression, melee, morale + rout; mundane traits.
3. `BattlefieldGenerator.cs` — procedural terrain mesh, 2–3 trench lines per side, wire, craters, 3 objectives.
4. `RtsCamera.cs` — WASD pan, wheel zoom, MMB orbit/tilt.
5. `RegimentView.cs` — one `MultiMeshInstance3D` per regiment; silhouette built from `VisualTag`; formation layout; remove instances on casualties.
6. Selection: click + box select; right-click move/face/attack/garrison.
7. Battle end → write surviving headcounts back to `GameState`, return to campaign.

Done when: a battle launched from the campaign is playable to victory/defeat and casualties sync; build clean; PROGRESS updated; committed.
