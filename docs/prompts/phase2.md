# Phase 2 — Western Front Campaign Map

Read: `docs/PROGRESS.md`, DESIGN §1 & §5. Skim existing `Scripts/Core` with Grep, not full reads.

Build:
1. `Scripts/Campaign/SectorGraph.cs` (pure) — 8–10 sectors, adjacency, owner, map position (Vector-free: use own struct or floats).
2. `Army.cs`, `Regiment.cs` (pure) — regiments reference UnitDefinition id + current headcount; movement points.
3. `CampaignSim.cs` — move, recruit (Req/Aether costs), end turn income, simple AI (advance toward weakest adjacent enemy sector).
4. `CampaignView.cs` — procedural 3D war-room table: sector discs, connection lines, army tokens with nation colors, camera, click-select + click-move.
5. UI: resource bar, recruit panel, End Turn button, pre-battle modal (Auto-Resolve / Command Trench Battle).
6. `AutoResolve.cs` — strength-based outcome; apply casualties to headcounts.

Done when: playable turn cycle with AI, battle modal appears, auto-resolve persists losses; build clean; PROGRESS updated; committed.
