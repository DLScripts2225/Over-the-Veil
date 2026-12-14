"""
Free batch 3D .glb generator using public HuggingFace Spaces (Hunyuan3D-2 / TRELLIS).
Requires: pip install gradio_client
Usage:    python Tools/AssetPipeline/generate_glb_free.py --unit fr_poilu
          python Tools/AssetPipeline/generate_glb_free.py --all
"""
import argparse
import json
import os
import shutil
from pathlib import Path

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--unit", help="Single visualTag from asset_manifest.json (e.g. fr_poilu)")
    parser.add_argument("--all", action="store_true", help="Generate all missing units")
    parser.add_argument("--space", default="tencent/Hunyuan3D-2", help="Free HuggingFace 3D Space ID")
    args = parser.parse_args()

    from gradio_client import Client  # pip install gradio_client

    here = Path(__file__).parent
    manifest = json.loads((here / "asset_manifest.json").read_text(encoding="utf-8"))
    out_dir = (here / manifest["outputDir"]).resolve()
    out_dir.mkdir(parents=True, exist_ok=True)

    targets = manifest["units"]
    if args.unit:
        targets = [u for u in targets if u["visualTag"] == args.unit]
    elif not args.all:
        parser.error("Specify --unit <visualTag> or --all")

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
            glb_path = next((p for p in (result if isinstance(result, (list, tuple)) else [result]) if isinstance(p, str) and p.endswith(".glb")), None)
            if glb_path and os.path.exists(glb_path):
                shutil.copy2(glb_path, dest)
                print(f"[OK] Saved {dest}")
            else:
                print(f"[WARN] Unexpected result for {tag}: {result}")
        except Exception as ex:
            print(f"[ERR] {tag} failed (Space queue/rate limit): {ex}")

if __name__ == "__main__":
    main()
