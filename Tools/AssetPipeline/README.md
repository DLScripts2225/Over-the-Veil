# Over the Veil — Free AAA Asset Automation Pipeline

All binary assets live under `Assets/` and are excluded from AI context via `.geminiignore`, `.gitignore`, and `.claude/settings.json` (zero extra quota cost).

## 1. Free 2K CC0 PBR Battlefield Terrain (Poly Haven)
Run once to auto-download 2K mud & grass Albedo + Normal maps:
```powershell
powershell -ExecutionPolicy Bypass -File Tools\AssetPipeline\download_pbr_textures.ps1
```
`BattlefieldGenerator.cs` and `Assets/Shaders/battlefield_terrain.gdshader` automatically detect and blend these textures on launch.

## 2. Drop-In `.glb` Unit Pipeline (3-Tier Runtime Loader)
`UnitAssetLoader.cs` + `RegimentView.cs` automatically detect `Assets/Models/Units/<VisualTag>.glb`:
1. **Rigged `.glb` (`Skeleton3D` or `AnimationPlayer` present):** Instantiates animated 3D characters on visual layer 2 and drives clips via `UnitAnimationMap.cs` with per-soldier phase offsets.
2. **Static `.glb` (no rig):** Merges all child meshes and relative transforms into one `ArrayMesh` for fast `MultiMeshInstance3D` rendering.
3. **Absent:** Cleanly falls back to procedural `UnitMeshBuilder` historical WWI soldiers/vehicles.

Audit which `.glb` files are present at any time:
```powershell
python Tools\AssetPipeline\generate_glb_free.py --check
```

## 3. Exact `.glb` Paths & Animation Clip Specification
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

## 4. Optional Free Generation & Mixamo Rigging
- **Batch static `.glb` generation:** `pip install gradio_client` then `python Tools\AssetPipeline\generate_glb_free.py --all` (or `--unit fr_poilu`), or copy prompts from `Tools/AssetPipeline/asset_manifest.json` into Tripo3D / Meshy.ai / Hyper3D Rodin.
- **Mixamo rigging:** Upload humanoid `.glb`/`.fbx` to [mixamo.com](https://www.mixamo.com), export `Rifle Idle`, `Rifle Run`, `Firing Rifle`, and `Dying`, and combine into `Assets/Models/Units/<visualTag>.glb` in Blender.
