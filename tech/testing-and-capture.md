# Automation, Playtests & Capture

## Verification Tiers

### 1. Pure C# Unit Tests
```powershell
dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q
```

### 2. Headless Godot Smoke Test
```powershell
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . --quit-after 120
```

### 3. AI vs. AI Battle Playtest Harness (`Scenes/Playtest.tscn`)
Reports (`.md` and `.csv`) are saved to `Playtests/` (git-ignored).

| Flag | Values / Meaning |
| :--- | :--- |
| `--a=ARMY` / `--b=ARMY` | Preset name or custom list (e.g. `"france"` or `"fr_poilu*2,fr_templars:8"`) |
| `--sa=STRAT` / `--sb=STRAT` | `Doctrine`, `HoldTheLine`, `AllOutAssault`, `FlankAndFix`, `BombardThenAdvance` |
| `--runs=N` / `--seed=N` | Number of battles (default `20`, or `6` for `--matrix`) and RNG seed |
| `--max-time=SECONDS` | Max battle duration (default `900`) |
| `--no-spells` / `--no-spells-a` / `--no-spells-b` | Disable Aether spellcasting |
| `--attacker=a\|b\|both` | Which side attacks (default `a`) |
| `--maps=varied\|fixed` | Seeded map per run or fixed layout (default `fixed`) |
| `--terrain=KIND` / `--fort=0..4` | `plains`, `forest`, `river`, `hills`, `mountain` and fort level |
| `--year=1914..1918` | War year (scales artillery accuracy) |
| `--match-power=R` | Trim men so attacker/defender power equals `R` |
| `--suite=balance` | Run all 7 balance pairs |
| `--matrix` | Run every strategy vs. every strategy |
| `--watch` | Open the real 3D battle scene with both sides AI-commanded |
| `--out=PATH` | Output folder (default `res://Playtests`) |

**Example Commands:**
```powershell
# Run the 7-pair balance suite on plains at equal power
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . Scenes/Playtest.tscn -- --suite=balance --terrain=plains --match-power=1 --seed=77 --runs=20

# Strategy matrix for France vs. Germany
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . Scenes/Playtest.tscn -- --a=france --b=germany --matrix --runs=6

# Watch an AI vs. AI battle live in 3D
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --path . Scenes/Playtest.tscn -- --a=entente --b=central --watch
```

---

## Capturing Verification Screenshots

`VerifyShotsRunner` (`Scripts/App/VerifyShotsRunner.cs`) renders the title screen, campaign map, Vimy Ridge (with Forward+ shader probes and active VFX), Passchendaele Bog, and Verdun Redoubt into `verify_shots/`.

```powershell
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --path . -- --capture-shots
Copy-Item "verify_shots\*.png" "docs\images\" -Force
```

Other capture flags wired in `Scripts/App/GameStateNode.cs`:
`--capture-screenshots`, `--capture-battle-video`, `--capture-showcase-video`, `--capture-playtest-review`, `--capture-extended-showcase`, `--capture-procedural-review`, and `--capture-full-game-showcase`.

---

## Reshooting the Trailer

The automated trailer pipeline in `Tools/Trailer/` requires `ffmpeg` and `node` on `PATH` and outputs to `artifacts/trailer/` (git-ignored):

```powershell
# Full trailer reshoot + edit (1080p, 90s)
.\Tools\Trailer\reshoot.ps1

# Refilm only specific shots
.\Tools\Trailer\reshoot.ps1 -Shots central,entente

# Re-edit existing footage without re-capturing
.\Tools\Trailer\reshoot.ps1 -EditOnly

# Capture a single shot manually with Godot Movie Maker
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --path . --fixed-fps 30 --write-movie out.avi -- --trailer-shot=central
```
