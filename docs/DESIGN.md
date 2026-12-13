# Over the Veil — Design

## Summary
Total War–style two-layer loop set on a supernatural WWI Western Front. Play the **Entente** (France & Britain) or **Central Powers** (Germany & Austria-Hungary). Move armies between sectors on a turn-based campaign map; clashes are auto-resolved or fought as real-time-with-pause trench battles. Combat generates **Aether**, which fuels faction spells and mythic units. Tone: gritty mud and artillery disrupted by occultism and alchemy — stylized and mythic, not grim realism.

## 1. Strategic campaign map (turn-based)
- Stylized 3D war-room tabletop map, 8–10 connected sectors: Flanders/Ypres, Picardy/Somme, Marne, Verdun, Champagne, Alsace-Lorraine, Ardennes, Rhineland (+ optional Artois, Argonne).
- Main menu: choose alliance.
- Army stacks move between connected sectors using movement points.
- Recruit/reinforce regiments with **Requisition** and **Aether**.
- End turn → basic AI opponent moves.
- Entering an enemy-held sector opens a pre-battle panel: **Auto-Resolve** or **Command Trench Battle**.
- Outcomes and surviving per-squad headcounts persist to the campaign.

## 2. Tactical trench battle (real-time with pause)
- Camera: WASD pan, wheel zoom, middle-mouse orbit/tilt. Speed: Pause / 1x / 2x.
- Regiments: left-click or box-select; right-click to move, set facing, attack, or garrison a trench segment.
- Battlefield: procedural 3D terrain, opposing multi-line trench networks, barbed wire, shell craters, muddy No Man's Land, 3 capture objectives.
- Combat: ranged volleys, trench cover bonuses, artillery/MG suppression, melee trench assaults, **Morale/Dread** bar (rout at 0).

## 3. Magic (Aether)
Both sides gain Aether over time and from casualties; spend on spells and supernatural reinforcements.
- **France — Luminous Wards:** *Aegis Sigil* (glowing barrier over a trench absorbs incoming fire); *Solar Flare* (blinds/suppresses squads in an area).
- **Britain — Storm & Fogcraft:** *Spectral Mist* (fog over No Man's Land conceals advancing infantry); *Arc Tempest* (lightning chains along wire and metal weapons).
- **Germany — Alchemical Blight:** *Viridian Barrage* (green-fire mortar strike, corrodes armor, lingering hazard zone); *Iron Hex Surge* (nearby armored units gain runic resistance + suppression immunity).
- **Austria-Hungary — Habsburg Necromancy:** *Raise the Mud-Dead* (summon/replenish spectral trench infantry from the fallen); *Dread Toll* (psychic terror wave drains morale in an area).

## 4. Stat scales
- Armor 0–100: flat % reduction vs non-AP small arms. Artillery/alchemy/lightning = AP.
- Speed 1.5 (siege/tank) – 6.5 (shock cavalry).
- Morale 0–100. `Unbreakable` never routs. `Dread`/`Terror` drain nearby enemy morale per second.
- Unit data lives in `docs/ROSTER.md` → implemented in `Scripts/Core/UnitRoster.cs`.

## 5. Architecture
- **Pure C# simulation, Godot presentation.** Campaign state, roster, battle math, morale, spells: no Godot types. Nodes/scenes only render and forward input.
- `UnitDefinition` immutable record: `Id, Nation, Name, IsSupernatural, ModelCount, HpPerModel, Armor, RangedDps, Range, MeleeDps, Morale, Speed, ReqCost, AetherCost, Traits, VisualTag`.
- Persistent `GameState` (autoload) + scene transition manager.
- Rendering: `MultiMeshInstance3D` per regiment; primitive silhouettes + nation colors; emissive shaders for supernatural units; GPU particles/shaders for gunfire, mud bursts, magic.
- `.tscn` files minimal; battlefield geometry generated in C#.

## 6. Nation palettes
France horizon blue + luminous gold · Britain khaki + storm cyan · Germany feldgrau + viridian green · Austria-Hungary pike gray + spectral violet.
