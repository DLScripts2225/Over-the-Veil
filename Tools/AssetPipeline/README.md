# Over the Veil — Free AAA Asset Automation Pipeline

All binary assets live under `Assets/` and are excluded from AI context via `.geminiignore`, `.gitignore`, and `.claude/settings.json` (zero extra quota cost).

## 1. Drop-In `.glb` Unit Pipeline (3-Tier Runtime Loader)
`UnitAssetLoader.cs` + `RegimentView.cs` automatically detect `Assets/Models/Units/<VisualTag>.glb`:
1. **Rigged `.glb` (`Skeleton3D` or `AnimationPlayer` present):** Instantiates animated 3D characters on visual layer 2 and drives clips via `UnitAnimationMap.cs` with per-soldier phase offsets.
2. **Static `.glb` (no rig):** Merges all child meshes and relative transforms into one `ArrayMesh` for fast `MultiMeshInstance3D` rendering.
3. **Absent:** Cleanly falls back to procedural `UnitMeshBuilder` historical WWI soldiers/vehicles.

Audit which `.glb` files are present at any time:
```powershell
python Tools\AssetPipeline\generate_glb_free.py --check
```

## 2. Exact `.glb` Paths & Animation Clip Specification
Place exported `.glb` files at `Assets/Models/Units/<visualTag>.glb`:
- **France:** `fr_poilu.glb`, `fr_beret.glb`, `fr_fieldgun.glb`, `fr_templar.glb`, `fr_cuirassier.glb`
- **Britain:** `gb_tommy.glb`, `gb_mg.glb`, `gb_tank.glb`, `gb_mistwalker.glb`, `gb_sapper.glb`
- **Germany:** `de_infantry.glb`, `de_sturm.glb`, `de_mortar.glb`, `de_ironhex.glb`, `de_alchemist.glb`
- **Austria-Hungary:** `ah_landwehr.glb`, `ah_fez.glb`, `ah_siegemortar.glb`, `ah_revenant.glb`, `ah_golem.glb`

### Scale & Orientation
- **Units:** Meters (`~1.76m` soldier height), origin at feet `(0, 0, 0)`.
- **Axes:** `Y-up`, `+Z` forward (standard glTF / Godot convention).

### Animation Clips (`AnimationPlayer`)
`UnitAnimationMap.cs` resolves canonical clip names (case-insensitive) as well as common Mixamo/Blender aliases:

| State | Canonical Clip | Accepted Aliases | Loop | Fallback if Missing |
|---|---|---|---|---|
| `Idle` | `idle` | `Rifle Idle`, `stand`, `breathing` | Yes | — |
| `Walk` | `walk` | `run`, `march`, `Rifle Walk`, `Rifle Run`, `move` | Yes | `idle` |
| `Fire` | `fire` | `shoot`, `firing`, `Firing Rifle`, `attack`, `aim` | No | `idle` |
| `Crouch` | `crouch` | `kneel`, `trench`, `cover`, `suppressed` | Yes | `idle` |
| `Melee` | `melee` | `bayonet`, `slash`, `strike`, `charge` | No | `fire` → `idle` |
| `Death` | `death` | `die`, `Dying`, `dead`, `fall` | No | Procedural prone fall |

## 3. Optional Free Generation & Mixamo Rigging
- **Batch static `.glb` generation:** `pip install gradio_client` then `python Tools\AssetPipeline\generate_glb_free.py --all` (or `--unit fr_poilu`), or copy prompts from `Tools/AssetPipeline/asset_manifest.json` into Tripo3D / Meshy.ai / Hyper3D Rodin.
- **Mixamo rigging:** Upload humanoid `.glb`/`.fbx` to [mixamo.com](https://www.mixamo.com), export `Rifle Idle`, `Rifle Run`, `Firing Rifle`, and `Dying`, and combine into `Assets/Models/Units/<visualTag>.glb` in Blender.

## Human soldiers (`soldiers/`)

Needs Blender 5.3 with the MPFB add-on, and the Mixamo clips named in `animate.py` as FBX files in `artifacts/mocap` (git-ignored; never commit them).

1. `blender -b --python Tools/AssetPipeline/soldiers/make.py -- poilu <repo>/artifacts/mocap <repo>/artifacts/soldiers model clips preview`
   builds the body and uniform, bakes the textures, fits the movements and renders poses to `artifacts/soldiers/preview`. Use full paths.
2. Copy `artifacts/soldiers/poilu_*.png` to `Assets/Models/Soldiers` and run Godot once with `--headless --path . --import`.
3. `<godot> --headless --path . -- --import-soldier=artifacts/soldiers/poilu.soldier`
4. Look it over: `--fixed-fps 30 --write-movie out.avi -- --trailer-shot=review-fr_poilu`

Line infantry and cavalry have three faces: repeat steps 1-3 for `poilu_b` and `poilu_c`. Movements are shared by all units of a kind (`rifle_poses.res`, `shield`, `undead`, `mounted`).
A new unit needs its own `soldiers/<name>.py` with `FACES` and `build(face)`, built from `tailor.py`, `headgear.py`, `outfit.py`, `parts.py` and `rifles.py`, and a line in `SkinnedSoldiers.LookOf`. Horses and riders come from `horse.py` and `mounted.py` (no Mixamo).

Guns, the tank hull, the Golem and the trench kit (`trench`, from `trench.py`) and the trees (`tree`, from `tree.py`): `blender -b --python Tools/AssetPipeline/soldiers/props.py -- <machine> <repo>/artifacts/soldiers`, copy the textures to `Assets/Models/Machines`, import, then `<godot> --headless --path . -- --import-machine=artifacts/soldiers/<machine>.prop`.

## Ground (`ground/`)
1. `blender -b --python Tools/AssetPipeline/ground/make_ground.py -- <repo>/artifacts/ground 2048` sculpts the four seamless tiles.
2. `<godot> --headless --path . -- --import-ground=artifacts/ground` compresses them into `Assets/Textures/Ground`.

How much grass and rubble each battlefield has is set in `materials/terrain_*.tres` (`grass_amount`, `rubble_amount`).

## Campaign map (`map/`)

Work files go to `artifacts/map` (git-ignored). Movement, borders and terrain costs stay in `EuropeMapData`; this only changes what is drawn.

1. `<godot> --headless --path . -- --export-map=artifacts/map` writes the rough heights and the city list.
2. `blender -b --python Tools/AssetPipeline/map/make_relief.py -- artifacts/map` erodes the heights into ridges, valleys and coasts.
3. `blender -b --python Tools/AssetPipeline/map/cities.py -- artifacts/map [city ids]` builds every city (intact and `_ruined`) and the tree clumps. Landmarks are in `landmarks.py`; which city has which is the `KNOWN` table in `cities.py`.
4. `<godot> --headless --path . -- --import-map=artifacts/map` saves `Assets/Textures/Map` and `Assets/Models/Map`.
5. Check with `--trailer-shot=review-map`.

## Buildings and pillboxes (`structures/`)

Work files go to `artifacts/structures` (git-ignored). Sizes must match `StructurePlacer`; `solid.py` holds the shared geometry.

1. `blender -b --python Tools/AssetPipeline/structures/make_masonry.py -- artifacts/structures 1024 2` bakes the six surfaces.
2. `blender -b --python Tools/AssetPipeline/structures/make_structures.py -- artifacts/structures [pillbox farm church wall]` builds each in four stages.
3. `<godot> --headless --path . -- --import-structures=artifacts/structures` saves `Assets/Textures/Masonry` and `Assets/Models/Structures`.
4. Check with `--trailer-shot=review-structures`.
