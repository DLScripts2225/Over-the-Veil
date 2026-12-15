"""
Free batch 3D .glb generator using public HuggingFace Spaces (Hunyuan3D-2 / TRELLIS).
Requires: pip install gradio_client
Usage:    python Tools/AssetPipeline/generate_glb_free.py --check
          python Tools/AssetPipeline/generate_glb_free.py --unit fr_poilu
          python Tools/AssetPipeline/generate_glb_free.py --all
"""
import argparse
import json
import os
import shutil
from pathlib import Path


def _extract_glb_path(result):
    """Recursively extract a .glb file path from gradio_client str/list/dict responses."""
    if isinstance(result, str) and result.lower().endswith(".glb"):
        return result
    if isinstance(result, dict):
        for key in ("path", "value", "url", "name"):
            if key in result:
                found = _extract_glb_path(result[key])
                if found:
                    return found
        for val in result.values():
            found = _extract_glb_path(val)
            if found:
                return found
    if isinstance(result, (list, tuple)):
        for item in result:
            found = _extract_glb_path(item)
            if found:
                return found
    return None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true", help="Audit which .glb unit assets exist vs procedural fallback")
    parser.add_argument("--unit", help="Single visualTag from asset_manifest.json (e.g. fr_poilu)")
    parser.add_argument("--all", action="store_true", help="Generate all missing units")
    parser.add_argument("--space", default="tencent/Hunyuan3D-2", help="Free HuggingFace 3D Space ID")
    args = parser.parse_args()

    here = Path(__file__).parent
    manifest = json.loads((here / "asset_manifest.json").read_text(encoding="utf-8"))
    out_dir = (here / manifest["outputDir"]).resolve()
    units = manifest["units"]

    if args.check:
        present = [u["visualTag"] for u in units if (out_dir / f"{u['visualTag']}.glb").exists()]
        missing = [u["visualTag"] for u in units if not (out_dir / f"{u['visualTag']}.glb").exists()]
        print(f"Unit .glb audit ({out_dir}): {len(present)}/{len(units)} custom .glb present, {len(missing)}/{len(units)} using procedural fallback.")
        if present:
            print("  Custom:", ", ".join(present))
        return

    from gradio_client import Client  # pip install gradio_client

    out_dir.mkdir(parents=True, exist_ok=True)
    targets = units
    if args.unit:
        targets = [u for u in units if u["visualTag"] == args.unit]
    elif not args.all:
        parser.error("Specify --check, --unit <visualTag>, or --all")

    print(f"Connecting to free HuggingFace Space: {args.space}...")
    client = Client(args.space)

    for u in targets:
        tag = u["visualTag"]
        dest = out_dir / f"{tag}.glb"
        if dest.exists():
            print(f"[SKIP] {dest.name} already exists")
            continue
        print(f"[GEN] {tag}: {u['prompt'][:80]}...")
        try:
            result = client.predict(caption=u["prompt"], api_name="/generation_all")
            glb_path = _extract_glb_path(result)
            if glb_path and os.path.exists(glb_path):
                shutil.copy2(glb_path, dest)
                print(f"[OK] Saved {dest}")
            else:
                print(f"[WARN] Unexpected result for {tag}: {result}")
        except Exception as ex:
            print(f"[ERR] {tag} failed (Space queue/rate limit): {ex}")


if __name__ == "__main__":
    main()
