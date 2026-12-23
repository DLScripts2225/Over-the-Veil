# Performance plan: 16 against 16 battle

Measured 2026-12-23. **Status: finished. Steps 1 and 2 are done (results just below); step 3 was declined on 2026-12-23, so the picture stays as it is.** Everything from "In short" on describes the game before the fixes.

## Result of steps 1 and 2

The same battle, event for event, filmed the same way (`artifacts/perf_capture/battle_after/battle.mp4`):

| | Before | After |
|---|---|---|
| Average FPS | 31.7 | **43.3** |
| 1% low | 22.6 fps | **32.9 fps** |
| p95 / p99 frame time | 38.1 / 42.8 ms | 26.9 / 29.4 ms |
| Average GPU time | 31.2 ms | 22.8 ms |
| Frames over 33 ms | 2,262 of 8,853 | 6 of 12,084 |
| Opening frame | 101 ms | 47 ms |
| Supply cart stalls | 11 of about 30 ms | none (1.3 ms at most) |
| First crater | 40 ms | no stall |

What was built:

- **Stalls:** one shared cart mesh (`SupplyCartView`), crater textures painted while loading (`DynamicCraterPool`), and a throwaway rehearsal of the first 2.5 seconds while loading (`BattleRehearsal`; a test proves that it leaves the real battle unchanged). 27 ms of the opening frame is still AI.
- **HUD:** `HudMask`, a mud-coloured sheet behind the bottom panel.
- **Soldiers:** `discard` only in the Mist-Walkers' shader, rest pose handed over once, two bones a vertex in shadows, lighter meshes for shadows only.
- **Ground:** its three slow noises come from a texture made while loading (`GroundNoise`).
- **Dropped:** blending each man's bones once per frame. A prototype showed that it would save only about 1 ms and add work for the processor.

With the HUD mask or the ground texture switched on and off in a frozen battle, the picture above the panel changed no more than between two shots of the same scene. The soldiers were compared by eye. Loading does more work now; how much longer it takes was not measured.

### Afterwards: the opening frame and the ground heights

- **Opening frame: 47 to 37 ms** (first 45 s, no recorder, `artifacts/perf_capture/opening`; no later frame over 31 ms). About half of the time counted as AI was the first smoke cloud, whose texture and materials were made on the spot. One is now made and thrown away while loading (`ArtilleryController.PreloadSmoke`), and so is every battle sound (`AudioManager.PreloadBattle`, about 80 ms of loading), which used to cost up to 5.5 ms at first use. 18 ms remain in the AI step, once per battle; not pursued.
- **Ground heights:** the bug under "Also noticed" was real and is fixed. The cache now follows `TerrainField.LayoutVersion` (`TerrainTexturesTests`).
- Do not time things with `GD.Print` in a captured battle: each line stalled a frame by 25 to 100 ms.

## In short

- The battle runs at **31.7 fps on average, 1% low 22.6 fps**. The graphics card sets the pace: it needs 31.2 ms of an average 31.5 ms frame. All timed game code together takes about 1.5 ms.
- The biggest cost is **drawing the soldiers** (10 to 14 ms). Next come **sun shadows** (8 to 12 ms, part of it the soldiers' own) and **the picture behind the bottom HUD panel**, which nobody sees (4 to 5 ms).
- Three things stall single frames: **supply carts** (about 30 ms, 11 times), **the first shell crater** (40 ms) and **the AI's first orders** (60 ms).
- Steering, AI scaling, HUD, minimap and garbage collection are not a problem at this size.

## The capture

| | |
|---|---|
| Film | `artifacts/perf_capture/battle/battle.mp4` (1920x1080, 288 s, 145 MB, not in git) |
| Raw data | `frames.csv`, `events.csv`, `info.json` beside it; effect tests in `artifacts/perf_capture/ablation*/ablation.csv` |
| Battle | Whole battle, 280 s at 1x, seed 16001, Shattered Woodline. Entente (attacking) won: Trench Sectors Captured |
| Armies | 16 regiments a side. Two batteries a side each bring a gun escort, so 18 squads a side; 286 against 331 men |
| Settings | Forward+, High, 1920x1080, VSync off, no frame cap, spells on, no synthetic reserves |
| Computer | GTX 1080 Ti, i9-10850K, Windows 11 |

| Metric | Result |
|---|---|
| Average FPS | 31.7 |
| 1% low / 0.1% low | 22.6 / 21.2 fps |
| Frame time p50 / p95 / p99 | 30.9 / 38.1 / 42.8 ms |
| Peak draw calls | 1,957 (up to 1,009 for shadows) |
| Peak primitives | 5.5 million (up to 4.2 million for shadows) |
| Video memory | 1,230 MB, steady |
| Collections gen 0 / 1 / 2 | 9 / 3 / 1; 33 ms paused in the whole battle, longest 6.9 ms |

The first 30 frames are left out of these figures; the worst of them is spike 1 below. 1% low is the average speed of the slowest 1% of frames.

### Worst spikes

| # | Battle time | Frame | What happened | Cause |
|---|---|---|---|---|
| 1 | 0.03 s | 101 ms | Battle opens, first smoke mortars | Simulation 72 ms, 60 of it the AI's first orders; the first supply carts 14 ms |
| 2 | 61.5 s | 48 ms | Camera moves in to mid range on the melee; Aegis Sigil cast at 59.2 s, 7 smoke clouds | Graphics card. Stays at 43 to 48 ms for two seconds |
| 3 | 1.2 s | 48 ms | First shell lands | `CraterSpawn` 39.8 ms |
| 4 | 76 to 79 s | 43 to 46 ms | After Spectral Mist and Dread Toll (72.6 s) and four new smoke clouds (73.1 s) | Graphics card, same mid camera |
| 5 | 4.3 to 38.6 s, 11 times | 38 to 42 ms | A supply cart sets off for the guns | Cart built from scratch, about 30 ms |

## What each effect costs

The battle was frozen and one thing at a time switched off. Figures are GPU ms saved. **The savings overlap and must not be added up.** The unchanged picture varied by up to 1 ms, so anything under about 1.5 ms is noise.

| Switched off | Smoke peak (10 s), player view | Smoke peak, mid view | Melee (77 s), player view | Melee, mid view |
|---|---|---|---|---|
| *Whole frame* | *28.1* | *29.9* | *31.4* | *36.8* |
| Soldiers | 10.6 | 10.1 | 12.9 | 14.2 |
| 3D at half resolution | 9.9 | 11.4 | 10.3 | 12.9 |
| All sun shadows | 8.8 | 11.5 | 8.1 | 11.9 |
| Soldiers' own shader (plain material instead) | 6.7 | 7.0 | 8.5 | 9.3 |
| Terrain | 6.8 | 5.3 | 6.4 | 3.3 |
| MSAA 4x (off / 2x) | 4.9 / 2.5 | 4.4 / 2.1 | 4.5 / 1.9 | 3.9 / 1.9 |
| Sun's angular size (PCSS soft shadows) | 3.7 | 6.3 | 2.4 | 4.7 |
| Picture behind the HUD panel | 3.7 | 3.6 | 3.7 | 5.1 |
| Blending between shadow splits | 3.4 | 4.3 | 3.0 | 5.0 |
| Soldiers' shadows | 2.9 | 2.5 | 2.9 | 5.1 |
| Soldier meshes at a third of the detail | 0.9 | 1.9 | 2.3 | 4.7 |
| GPU particles (15 systems, mostly smoke) | 2.1 | 3.6 | 1.6 | 2.4 |
| Combat lights (17 and 8 `OmniLight3D`) | 2.0 | 1.9 | 1.8 | noise |

**Near or below the noise:** volumetric fog, ground mist, SSAO, SSIL, SSR, glow, puff pools, contact shadow decals, crater decals, and the shadows cast by terrain and scenery. They can stay as they are.

## Ranked bottlenecks

1. **Soldiers, 10 to 14 ms.** `Assets/Shaders/soldier_skinned.gdshader`, `Scripts/Battle/RegimentView.cs`, `Scripts/Battle/SkinnedSoldiers.cs`. Most of it is the shader. `vertex()` blends up to four bones, each from several poses, for every vertex, and again for every shadow split. `fragment()` contains a `discard` that only mist troops need, but every soldier carries it; that normally costs the early depth test and the cheap shadow path (read from the code, not yet measured by itself). Each regiment's `MultiMesh` also picks one level of detail for all its men.
2. **Sun shadows, 8 to 12 ms.** `Scripts/Battle/BattleAtmosphere.cs` (`BuildSun`). Four splits, blended, with PCSS softness. The cost is mostly soft sampling, split blending and soldiers; terrain and scenery casting is almost free.
3. **Picture hidden behind the HUD, 4 to 5 ms.** `Scripts/Battle/BattleScreen.HudBuild.cs`. The bottom panel covers 33 to 40% of the screen and is about 94% opaque, but the battle behind it is fully drawn.
4. **Terrain, 3 to 7 ms.** `shaders/passchendaele_mud_water.gdshader`: three `fbm` noises and 4 to 12 texture reads per pixel.
5. **Smoke, 2 to 4 ms at its peak.** `Scripts/Battle/ArtilleryController.cs` (`OnSmokeDeployed`): large overlapping see-through sheets.
6. **Stalls (hurt the lows, not the average).**
   - `SupplyCartView` constructor: builds its cart mesh again for every cart. A separate timed run put 28 to 30 ms of each stall in this constructor.
   - `DynamicCraterPool.SpawnCrater`: only the first crater is slow (39.8 ms; later ones under 1 ms), which fits `DecalTextures.CraterAlbedo` and `CraterNormal` being painted on first use.
   - `BattleSim` AI step: 60 ms on the opening frame and 17 ms at 1.6 s, then 0.03 ms on average. Probably first-time compilation plus every squad planning at once; to be split up before fixing.

### Checked and not worth work now

| Suspect | Average per frame | Note |
|---|---|---|
| Whole simulation | 0.18 ms | Movement 0.07, AI 0.03 |
| Soldier steering | 0.57 ms | p99 1.2 ms |
| Regiment views, including contact shadows | 0.49 ms | |
| Minimap / HUD | 0.11 / 0.02 ms | Already throttled |
| Wire rebuilding | 0.01 ms | 5.4 ms at worst |
| Allocation | 11 KB | |

Even perfect versions of all of these would save at most 1.5 ms, and nothing visible while the graphics card is the limit.

## Fix plan

Gains are estimates from the tables above, for this computer.

### Step 1: remove the stalls (no visual change)

| Fix | Files | Expected gain |
|---|---|---|
| Build the cart mesh once and share it | `SupplyCartView.cs` | 11 stalls of about 30 ms gone |
| Paint crater textures while the battle loads | `DecalTextures.cs`, `DynamicCraterPool.cs` | One 40 ms stall gone |
| Time the AI's opening step in parts, then warm it up during loading or spread first orders over a few ticks | `BattleSim.cs` and its AI files | Opening frame from 101 ms to about 40 |

Spreading out orders could change battle results slightly, so warming up comes first; the balance tests must still pass.

### Step 2: stop drawing what nobody sees

| Fix | Files | Expected gain | Visual change |
|---|---|---|---|
| Mask the 3D picture behind the bottom HUD panel | New small view class, `BattleScreen.HudBuild.cs` | 3.5 to 5 ms (measured) | **Tiny:** the panel lets about 6% of the battle shine through; that would become plain dark |
| Give `discard` only to mist troops, through a second shader | `soldier_skinned.gdshader`, `SkinnedSoldiers.cs` | 1 to 3 ms | None |
| Blend each man's bones once per frame into a texture that all passes read | `soldier_skinned.gdshader`, `RegimentView.cs`, `SkinnedSoldiers.cs` | 2 to 4 ms | None intended; compare film frames |
| Simpler meshes for soldiers' shadows only | `RegimentView.cs`, `SkinnedSoldiers.cs` | 1 to 2 ms | None expected at the usual distances |
| Bake the terrain's slow noise into a texture | `passchendaele_mud_water.gdshader`, `TerrainMeshBuilder.cs` | 1 to 2 ms | None intended; compare film frames |

### Step 3: small trade-offs (declined, not built)

| Fix | Files | Expected gain | What you might notice |
|---|---|---|---|
| Shadow split blending off | `BattleAtmosphere.cs` | 3 to 5 ms | Possible faint line where shadow sharpness changes |
| Fixed soft shadows in place of PCSS | `BattleAtmosphere.cs` | 2.5 to 6 ms | Shadows equally soft everywhere, not softer further from the object |
| Fewer, denser smoke sheets | `ArtilleryController.cs`, `SmokeVisualConfig` | 1 to 2 ms in barrages | Slightly less layered smoke |
| Lower soldier detail beyond about 40 m | `RegimentView.cs` | 1 to 3 ms | Slightly simpler distant men |

MSAA 2x would save about 2 ms, but I advise against it: rifles, wire and bare trees would shimmer.

### What to expect

| | Average | 1% low |
|---|---|---|
| Now | 32 fps | 23 fps |
| After steps 1 and 2 | 40 to 45 fps | 28 to 33 fps |
| With the two shadow trade-offs too | 48 to 56 fps | 34 to 42 fps |

These allow for overlapping savings and are rough. I would repeat the same capture after each step and stop if a fix does not earn its place.

## Limits of these figures

- The recorder cost about 3%: over the same first 90 s, 32.6 fps while filming against 33.6 without, and 1% low 22.0 against 23.4.
- The game ran on the Godot editor's engine with optimised C#. An exported release build should be a little faster.
- One battle on one map and one computer. The camera followed the fighting through four set views, 20 s each.
- The frozen moments come from a fast-forwarded copy of the battle, so they resemble the filmed moments but do not match them man for man.
- The plain-material test also removes texture maps and poses, so 7 to 9 ms is the most that shader work could save.

## Also noticed

`TerrainTextures._heightCache` is filled once and nothing in the code clears it. A second battle on another map in the same session may therefore use the first map's ground heights. Found by reading, not tested.

## Repeating it

```powershell
.\Tools\Perf\run_perf_capture.ps1 -Name after_step1
python Tools\Perf\analyse.py artifacts\perf_capture\after_step1
```

`-NoVideo` leaves out the recorder, `-Seconds N` stops early and `-Ablate N` repeats the effect tests at second N. The timers work only with `--capture-perf-battle`; in normal play each one is a single flag check.
