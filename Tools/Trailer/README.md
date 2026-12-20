# Trailer reshoot

Films the current build and cuts a 1080p trailer: 60 seconds plus any `hold` time in `scenes.json` (currently 11 seconds, on the map scenes). Needs `ffmpeg` and `node` on PATH.

```powershell
.\Tools\Trailer\reshoot.ps1
```

- `-Shots central,defeat` refilms only those shots; `-EditOnly` re-edits existing footage.
- Shots are staged in `Scripts/App/TrailerShotRunner.cs` (armies, cameras, spells). One shot by hand: `<godot> --path . --fixed-fps 30 --write-movie out.avi -- --trailer-shot=central`.
- `lines.json` is the narration, one line per scene. `scenes.json` is the matching clips and on-screen labels. Cuts follow the narration length automatically.
- `score.js` synthesizes the music. Footage goes to `artifacts/trailer/` (git-ignored).
- `conquest` (`TrailerConquestShot.cs`) is one unstaged campaign: recruit, take Metz by capturing two sectors, then play on until the campaign is won. Plans are in `SectorAssaultPlan.cs` and `FrontAdvancePlan.cs`.
- Voice: uses Piper if `piper.exe` (any subfolder) and `alan.onnx` + `alan.onnx.json` are in `C:\Game Screenshots\voice`; otherwise the Windows voice. `narrate.js` merges paired vowels for newer voices, which `piper.exe` alone cannot read.

Battles are played by the playtest AI, so balance changes can flip a result. The edit stops with a message if a battle, the capture of Metz or the campaign ends differently from what the trailer claims; adjust the armies or plans in `Scripts/App`. Only the armies and spell Aether in the `entente`, `central` and `defeat` battles are staged.
