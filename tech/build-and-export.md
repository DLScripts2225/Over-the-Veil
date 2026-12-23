# Build, Export & Playtest

Developer guide for building, exporting, and troubleshooting **Over the Veil** (Godot 4.8 .NET, C# / `net10.0`, Forward+).

---

## Building & Running Locally

### Prerequisites
- **Godot 4.8 .NET (Mono)** — repo convention paths:
  - Desktop: `C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe`
  - Laptop: `C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`
- **.NET 10 SDK** (`net10.0`) with `C:\Program Files\dotnet` on `PATH`

### Common Commands
```powershell
# Build solution (quiet output)
dotnet build --nologo -v q

# Run pure-C# unit tests
dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q

# Headless smoke test (loads main scene and exits after 120 frames)
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . --quit-after 120

# Open in Godot Editor
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --editor --path .
```

---

## Exporting the Project in Godot

> `export_presets.cfg` is git-ignored in `.gitignore`, so each developer machine creates or imports its own Windows Desktop preset.

1. **Install Export Templates:** Open **Editor → Manage Export Templates** and install the matching **Godot 4.8 .NET (Mono)** templates.
2. **Create Windows Preset:** Open **Project → Export → Add… → Windows Desktop**.
   - **Icon:** `project.godot` currently sets `config/icon="res://icon.svg"`. For a native Windows `.exe` icon, supply a multi-size `.ico` (256×256 down to 16×16) and configure **Editor Settings → Export → Windows → rcedit**.
3. **Export the Build:** Click **Export Project…**, choose **Release** (or uncheck **Export With Debug**), and save to `Build/OverTheVeil.exe` (git-ignored).
4. **Keep Files Together:** Always distribute the `.exe` together with its companion `OverTheVeil.pck` and `data_OverTheVeil_windows_x86_64/` folder.
5. **Optional CLI Export:**
   ```powershell
   C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . --export-release "Windows Desktop" Build/OverTheVeil.exe
   ```

---

## Troubleshooting Common Godot .NET Build & Export Errors

| Symptom | Cause | Fix |
| :--- | :--- | :--- |
| `dotnet` not found / SDK mismatch | `C:\Program Files\dotnet` missing from `PATH` or missing **.NET 10 SDK** (`net10.0`) | Install the .NET 10 SDK and add `C:\Program Files\dotnet` to `PATH`. |
| Missing or mismatched export templates | Standard (non-Mono) Godot templates installed | Open **Editor → Manage Export Templates** and install **Godot 4.8 .NET** templates. |
| Stale C# / MSBuild cache or broken restore | Corrupt NuGet/MSBuild artifacts | Delete `bin/`, `obj/`, and `.godot/mono/`, then run `dotnet restore` and `dotnet build`. |
| Assembly file lock (`being used by another process`) | Stray Godot editor, game, or headless console process | Close all running Godot processes before rebuilding. |
| `rcedit` / Windows icon export fails | Missing `rcedit` path or invalid `.ico` | Set **Editor Settings → Export → Windows → rcedit** and verify the `.ico` contains 256×256 down to 16×16 frames. |
| Exported `.exe` crashes immediately | Missing companion folder or `.pck` | Keep `data_OverTheVeil_windows_x86_64/` and the `.pck` in the same folder as the `.exe`. |
| Headless CLI / `--capture-shots` prints no output | Using the GUI Godot binary instead of console | Run `Godot_v4.8-stable_mono_win64_console.exe` on Windows. |
