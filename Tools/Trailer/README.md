# Trailer reshoot

Films the current build and cuts a 60-second 1080p trailer. Needs `ffmpeg` and `node` on PATH.

```powershell
.\Tools\Trailer\reshoot.ps1
```

- `-Shots central,defeat` refilms only those shots; `-EditOnly` re-edits existing footage.
- Shots are staged in `Scripts/App/TrailerShotRunner.cs` (armies, cameras, spells). One shot by hand: `<godot> --path . --fixed-fps 30 --write-movie out.avi -- --trailer-shot=central`.
- `lines.json` is the narration, one line per scene. `scenes.json` is the matching clips and on-screen labels. Cuts follow the narration length automatically.
- `score.js` synthesizes the music. Footage goes to `artifacts/trailer/` (git-ignored).
- Voice: uses Piper if `piper.exe` (any subfolder) and `alan.onnx` + `alan.onnx.json` are in `C:\Game Screenshots\voice`; otherwise the Windows voice.

Battles are played by the playtest AI, so balance changes can flip a result. The edit stops with a message if the "victory" battle is lost or the "defeat" battle is won; adjust the armies in `TrailerShotRunner.cs`. The campaign victory screen and spell Aether are staged.
