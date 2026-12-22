@AGENTS.md

# Over the Veil — Claude guide

`AGENTS.md` above holds the shared rules (reading, building, testing, Godot paths). Only the extras are here.

Supernatural WWI Western Front strategy game: turn-based campaign map + real-time-with-pause trench battles.

- `Scripts/App`: autoload `Game` (GameStateNode) and SceneRouter (all scene paths). `Scenes/`: minimal `.tscn` (root node + script); build geometry in C#.
- Namespaces `OverTheVeil.<Folder>`, file-scoped; records for immutable data.
- No downloaded art: visuals are procedural. One exception, agreed with the user: soldiers use MPFB bodies and Mixamo movements, built by `Tools/AssetPipeline/soldiers` into `Assets/Models/Soldiers`. Never commit raw Mixamo files.
- Open task briefs live in `docs/prompts/`; finished ones in `docs/archive/`.
