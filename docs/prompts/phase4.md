# Phase 4 — Supernatural Spells, Unit Traits & Polish

Read: `docs/PROGRESS.md`, DESIGN §3. ROSTER for supernatural traits.

Build:
1. `Scripts/Magic/AetherPool.cs` — battle Aether gain over time + on casualties (Landwehr +25%).
2. `SpellDefinition.cs` + `SpellBook.cs` — 8 spells (2 per nation), costs, cooldowns, area/target type; effects applied in pure sim.
3. Spell bar UI with targeting reticle; procedural VFX (GPU particles/shaders) per spell.
4. Supernatural traits: auras, Shroud Step invisibility, corrosive pools, Dread/Terror drain, Unbreakable, chain lightning, wire crushing.
5. Basic battle AI: advance, garrison, fire, cast when affordable.
6. Minimal HUD: selected unit card, morale/hp bars, Aether meter, speed controls.

Done when: each nation's spells and supernatural units work in battle; build clean; PROGRESS updated; committed.
