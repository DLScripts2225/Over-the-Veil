# Over the Veil — Free AAA Asset Automation Pipeline

All binary assets live under `Assets/` and are excluded from AI context via `.geminiignore` and `.claude/settings.json` (zero extra quota cost).

## 1. Free 2K CC0 PBR Battlefield Terrain (Poly Haven)
Run once to auto-download 2K mud & grass Albedo + Normal maps:
```powershell
powershell -ExecutionPolicy Bypass -File Tools\AssetPipeline\download_pbr_textures.ps1
```
`BattlefieldGenerator.cs` and `Assets/Shaders/battlefield_terrain.gdshader` automatically detect and blend these textures on launch.

## 2. Free AI 3D `.glb` Unit Models
`UnitAssetLoader.cs` automatically loads any `.glb` placed in `Assets/Models/Units/<VisualTag>.glb` (e.g., `fr_poilu.glb`, `gb_tank.glb`, `ah_golem.glb`) and falls back to procedural models for any unit not yet generated.

**Option A — Automated batch via Free HuggingFace Space (Hunyuan3D-2):**
```powershell
pip install gradio_client
python Tools\AssetPipeline\generate_glb_free.py --unit fr_poilu
python Tools\AssetPipeline\generate_glb_free.py --all
```

**Option B — Free Web Tiers (Tripo3D / Meshy.ai / Hyper3D Rodin):**
Copy prompts from `Tools/AssetPipeline/asset_manifest.json`, export `.glb`, and save as `Assets/Models/Units/<visualTag>.glb`.

## 3. Free Auto-Rigging & Animations (Mixamo)
1. Upload any humanoid `.glb` / `.fbx` from Step 2 to [mixamo.com](https://www.mixamo.com) (free Adobe account).
2. Auto-rig and download animations (`Rifle Idle`, `Rifle Run`, `Firing Rifle`, `Dying`).
3. Export combined rigged `.glb` from Blender (or Godot import) to `Assets/Models/Units/<visualTag>.glb`.
