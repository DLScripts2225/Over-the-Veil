# Over the Veil

> Supernatural World War I strategy — a **turn-based 1914 Europe campaign** paired with **real-time-with-pause tactical trench battles**. Built in **Godot 4.8 .NET (C# / .NET 10)** with procedural visuals, Forward+ rendering, and a strict pure-C# simulation boundary.

![Godot 4.8 .NET](https://img.shields.io/badge/Godot-4.8_.NET-478CBF?logo=godotengine&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![Renderer](https://img.shields.io/badge/Renderer-Forward%2B-orange)
![Tests](https://img.shields.io/badge/Tests-327_Passing-brightgreen)

![Over the Veil Title Screen](docs/images/title_screen.png)

---

## Table of Contents

1. [How the Game Works](#how-the-game-works)
   - [Strategic Campaign Layer](#strategic-campaign-layer)
   - [Tactical Trench Battles](#tactical-trench-battles)
   - [Aether Magic System](#aether-magic-system)
2. [The Four Nations (Entente vs. Central Powers)](#the-four-nations-entente-vs-central-powers)
3. [Complete Unit Roster](#complete-unit-roster)
4. [Building & Running Locally](#building--running-locally)
5. [Exporting the Project in Godot](#exporting-the-project-in-godot)
6. [Troubleshooting Common Godot .NET Build & Export Errors](#troubleshooting-common-godot-net-build--export-errors)
7. [Running Playtests](#running-playtests)
8. [Reshooting the Trailer & Screenshots](#reshooting-the-trailer--screenshots)
9. [Project Architecture & Repo Map](#project-architecture--repo-map)

---

## How the Game Works

**Over the Veil** combines two tightly coupled layers: a grand-strategy map of 1914 Europe and real-time-with-pause 3D trench warfare. Every battle outcome feeds surviving regiments, remaining munitions, harvested Aether, and fort damage straight back into the campaign.

```mermaid
flowchart LR
    subgraph Campaign["Strategic Campaign (Turn-Based)"]
        A[Manage Provinces & Economy] --> B[Recruit, Build & Issue Edicts]
        B --> C[Move Armies Across 1914 Europe]
        C --> D{Army Meets Enemy\nor Hostile City?}
    end

    subgraph Battle["Tactical Trench Battle (RTWP)"]
        E[BattleHandoff: Setup + Rules] --> F[Deploy Line & Reserves]
        F --> G[Fight for 3 Front Sectors\n& Command Trench]
        G --> H[Outcome: Survivors, Munitions,\nAether & Fort Damage]
    end

    D -- "Fight Manually" --> E
    D -- "Auto-Resolve" --> I[Odds-Fitted Result]
    H --> J[Apply to Campaign & Advance Turn]
    I --> J
    J --> A
```

### Strategic Campaign Layer

![1914 Europe Strategic Campaign Map](docs/images/campaign_map.png)
*The 1914 European theater with tiered settlements, borders, armies, and province management.*

- **Map & Victory Condition:** 1914 Europe spans **51 tiered settlements** (Capitals = **10 VP**, Major Cities = **5 VP**, Towns = **1 VP**). Win by capturing enemy cities worth **60 victory points** or taking **4 enemy capitals**. If neither side achieves victory by **turn 60**, the side with more victory points wins.
- **6-Resource Economy (`Scripts/Core/Resources.cs`):** Every turn tracks **Treasury**, **Food**, **Coal & Steel**, **Munitions** (converted from Coal & Steel), **Manpower**, and **Aether**.
  - **Maritime Blockade:** The Central Powers suffer a progressive Food penalty from turn 8 unless they capture **2** Entente ports; Entente maritime ports gain a progressive bonus from turn 6.
  - **Manpower Overdraft:** Dropping below **250** Manpower reduces industrial output to **75%**.
  - **Upkeep:** Every regiment costs Treasury, Food (0 for unbreakable supernatural units), Coal & Steel (artillery/armored), and Aether (supernatural units).
- **Edicts, Taxes & Public Order:** Provinces have **Low / Normal / High** tax rates (`0.75×` / `1.0×` / `1.30×` tax) and **Public Order** (0–100) scaling yields from `0.40×` at 0 up to `1.10×` at 90+.
- **Armies, Garrisons & Fort Damage:** Field armies move freely across the terrain nav graph with zone-of-control interception. When an army defends inside its own city, the **city garrison fights beside it** (`CityDefence`). Shell damage to trenches and pillboxes persists onto the campaign map as `FortDamage` and can be repaired over time.
- **Saves (`SaveSlots`):** Supports **Autosave** (`campaign_autosave.json`), **Previous** (`campaign_autosave_previous.json`), and **3 manual slots** (`campaign_save.json`, `campaign_save_2.json`, `campaign_save_3.json`). New `CampaignPersistence` fields include safe defaults for older saves.

### Tactical Trench Battles

![Vimy Ridge Trench Battle](docs/images/vimy_ridge.png)
*Vimy Ridge showcasing Forward+ lighting, mud/water shaders, live artillery VFX, and an active Aegis Sigil.*

- **Asymmetric Roles:** Battles pit an **Attacker** against a dug-in **Defender** using one shared source of truth (`BattleRulesConfig` in `Scripts/Core/BattleHandoff.cs`).
- **Objectives & Timers:**
  - **3 Front Sectors** (`27s` capture time) and a **Command Trench** (`32s` capture time), each with an `8.5m` capture zone.
  - **Assault Momentum:** Starts at `max(50, 25 × regiments)` with a **15% breakthrough refund** (`BreakthroughRefundRatio = 0.15f`) on sector capture.
  - **Stalemate Timer:** **900 seconds (15 minutes)** — if the attacker fails to break through, the defender holds.
- **Terrain, Cover & Destruction:**
  - **Hasty Trenches:** Up to **3** uses (`12s` dig time), halving incoming rifle damage (`0.50×`) and reducing artillery damage (`0.80×`) and suppression (`0.85×`).
  - **Go-to-Ground & Woods:** Infantry halted in the open go prone/kneel after `1.5s` (`0.80×` rifle, `0.85×` artillery damage). Woods grant `0.85×` rifle cover.
  - **Artillery & Trench Repair:** Shells damage trenches (`0.25` heavy / `0.10` light) and pillboxes (`0.15` heavy / `0.015` light) and suppress on near-misses. Quiet garrisons repair their own trenches (`0.01/s`, **2×** faster for sappers/Iron Hex).
- **Quick-Reference Battlefield Variants:**

| Passchendaele Bog (Seed 102) | Verdun Redoubt (Seed 103) |
| :---: | :---: |
| ![Passchendaele Bog](docs/images/passchendaele_bog.png) | ![Verdun Redoubt](docs/images/verdun_redoubt.png) |

### Aether Magic System

**Aether** (`Scripts/Magic/AetherPool.cs`) is shared per alliance during battle:
- **Pool:** Starts at **25**, caps at **100**.
- **Regeneration:** Passively gains **+1.1 Aether/sec**.
- **Casualty Harvest:** Losing a soldier grants **+0.9 Aether** (×**1.25** for Austrian `MassConscription` Landwehr), while the enemy harvests **+0.4 Aether** per kill.
- **Campaign Carry-In:** Taking command of a battle spends up to **20** campaign Aether (⅓ of the alliance pool) to add **+1.5** battle Aether per campaign Aether spent.

---

## The Four Nations (Entente vs. Central Powers)

Each nation has a distinct color palette, tactical identity, magic school, and 2 spells verified from `Scripts/Core/Enums.cs` and `Scripts/Magic/SpellBook.cs`.

| Nation | Alliance | Palette (Primary / Accent) | Magic School | Spells (Cost / Cooldown / Radius / Duration) |
| :--- | :--- | :--- | :--- | :--- |
| **France** | Entente | Horizon Blue `#7899C7` / Luminous Gold `#FFD659` | Luminous Wards | **Aegis Sigil** (`25` / `18s` / `10m` / `8s`, Friendly): Shields your men, who take half the harm.<br>**Solar Flare** (`20` / `14s` / `11m` / `6s`, Enemy): Blinds and pins the enemy. |
| **Britain** | Entente | Khaki `#9E8F61` / Storm Cyan `#4CE6F2` | Storm & Fogcraft | **Spectral Mist** (`22` / `16s` / `12m` / `9s`, Friendly): Hides your advancing men.<br>**Arc Tempest** (`30` / `20s` / `9m` / `2s`, Enemy): Lightning that leaps between enemies and pierces armour. |
| **Germany** | Central Powers | Feldgrau `#737A6B` / Viridian Green `#4DF28C` | Alchemical Blight | **Viridian Barrage** (`28` / `18s` / `10m` / `8s`, Enemy): Green fire that eats at everyone in it.<br>**Iron Hex Surge** (`24` / `17s` / `10m` / `8s`, Friendly): Runes harden your men, and nothing pins them. |
| **Austria-Hungary** | Central Powers | Pike Gray `#8C949E` / Spectral Violet `#AD73FF` | Habsburg Necromancy | **Raise the Mud-Dead** (`30` / `22s` / `11m` / `2s`, Friendly): Raises fallen men to fight again.<br>**Dread Toll** (`22` / `15s` / `12m` / `5s`, Enemy): Terror that drains the enemy's morale. |

---

## Complete Unit Roster

All **20 units** (5 per nation: 3 Mundane, 2 Supernatural) verified directly from `Scripts/Core/UnitRoster.cs`.

<details>
<summary><strong>France (Entente) — 5 Units</strong></summary>

| Unit | Type | Models | HP/Model | Armor | Atk | Range | Melee | Morale | Speed | Req Cost | Aether | Traits |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **Poilu Line Infantry** | Mundane | 28 | 100 | 10 | 12 | 28 | 11 | 75 | 4.2 | 100 | 0 | `Elan` |
| **Chasseurs Alpins** | Mundane | 20 | 105 | 10 | 15 | 32 | 10 | 80 | 5.2 | 140 | 0 | `LightFoot` |
| **Canon de 75mm** | Mundane | 4 | 90 | 5 | 45 | 75 | 4 | 65 | 2.0 | 200 | 0 | `RapidFire`, `Artillery`, `ArmorPiercing` |
| **Templars of the Marne** | **Supernatural** | 12 | 240 | 65 | 16 | 26 | 26 | 95 | 3.8 | 180 | 35 | `AegisAura`, `Armored` |
| **Radiant Cuirassiers** | **Supernatural** | 10 | 290 | 50 | 12 | 24 | 34 | 90 | 6.5 | 220 | 45 | `BlindingCharge`, `Cavalry` |

</details>

<details>
<summary><strong>Britain (Entente) — 5 Units</strong></summary>

| Unit | Type | Models | HP/Model | Armor | Atk | Range | Melee | Morale | Speed | Req Cost | Aether | Traits |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **Tommy Riflemen** | Mundane | 28 | 100 | 10 | 15 | 30 | 9 | 78 | 4.2 | 105 | 0 | `MadMinute` |
| **Vickers MG Team** | Mundane | 6 | 95 | 10 | 38 | 42 | 4 | 70 | 2.6 | 150 | 0 | `HeavySuppression` |
| **Mark IV Landship** | Mundane | 1 | 1800 | 85 | 40 | 36 | 35 | 95 | 2.2 | 300 | 0 | `TrenchCrosser`, `WireCrusher`, `Armored` |
| **Mist-Walkers** | **Supernatural** | 16 | 130 | 20 | 14 | 18 | 26 | 85 | 5.4 | 160 | 30 | `ShroudStep` |
| **Tempest Sappers** | **Supernatural** | 10 | 140 | 30 | 30 | 22 | 12 | 80 | 4.0 | 190 | 40 | `ArcConduit`, `ArmorPiercing` |

</details>

<details>
<summary><strong>Germany (Central Powers) — 5 Units</strong></summary>

| Unit | Type | Models | HP/Model | Armor | Atk | Range | Melee | Morale | Speed | Req Cost | Aether | Traits |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **Infanterie Regiment** | Mundane | 28 | 105 | 12 | 13 | 29 | 11 | 80 | 4.2 | 110 | 0 | `DisciplinedVolley` |
| **Sturmtruppen** | Mundane | 18 | 135 | 25 | 22 | 18 | 22 | 88 | 5.0 | 175 | 0 | `TrenchRaiders` |
| **Minenwerfer Crew** | Mundane | 5 | 90 | 5 | 50 | 55 | 4 | 65 | 2.2 | 185 | 0 | `HighArcBombard`, `Indirect`, `Artillery`, `ArmorPiercing` |
| **Iron Hex Squads** | **Supernatural** | 12 | 270 | 62 | 18 | 23 | 28 | 95 | 3.6 | 210 | 40 | `RunicPlate`, `WireCrusher`, `Armored` |
| **Blight Alchemists** | **Supernatural** | 10 | 125 | 25 | 24 | 26 | 9 | 78 | 4.0 | 180 | 35 | `ViridianHazard`, `ArmorPiercing` |

</details>

<details>
<summary><strong>Austria-Hungary (Central Powers) — 5 Units</strong></summary>

| Unit | Type | Models | HP/Model | Armor | Atk | Range | Melee | Morale | Speed | Req Cost | Aether | Traits |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **k.u.k. Landwehr** | Mundane | 32 | 90 | 8 | 10 | 27 | 9 | 65 | 4.3 | 85 | 0 | `MassConscription` |
| **Bosniak Assault Bn.** | Mundane | 20 | 125 | 15 | 12 | 22 | 23 | 85 | 4.8 | 150 | 0 | `FierceResolve` |
| **Skoda 305mm Mortar** | Mundane | 4 | 110 | 10 | 85 | 85 | 3 | 65 | 1.5 | 260 | 0 | `FortressBreaker`, `Indirect`, `Artillery`, `ArmorPiercing` |
| **Mud-Dead Revenants** | **Supernatural** | 24 | 95 | 15 | 0 | 0 | 14 | Unbreakable | 3.7 | 120 | 25 | `DreadUndying`, `Unbreakable`, `Dread` |
| **Prague Golem** | **Supernatural** | 1 | 1900 | 80 | 0 | 0 | 62 | Unbreakable | 2.6 | 280 | 60 | `ColossusTerror`, `Unbreakable`, `Terror`, `WireCrusher`, `Armored` |

</details>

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

> Note: `export_presets.cfg` is git-ignored in `.gitignore`, so each developer machine creates or imports its own Windows Desktop preset.

1. **Install Export Templates:** Open **Editor → Manage Export Templates** and install the matching **Godot 4.8 .NET (Mono)** templates.
2. **Create Windows Preset:** Open **Project → Export → Add… → Windows Desktop**.
   - **Icon:** `project.godot` currently sets `config/icon="res://icon.svg"`. For a native Windows `.exe` icon, supply a multi-size `.ico` (256×256 down to 16×16) and configure `Editor Settings → Export → Windows → rcedit`.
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

---

## Running Playtests

There are three verification tiers:

1. **Pure C# Unit Tests**
   ```powershell
   dotnet test Tests/OverTheVeil.Tests.csproj --nologo -v q
   ```
2. **Headless Godot Smoke Test**
   ```powershell
   C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --headless --path . --quit-after 120
   ```
3. **AI vs. AI Battle Playtest Harness (`Scenes/Playtest.tscn`)**
   Reports (`.md` and `.csv`) are written to `Playtests/` (git-ignored).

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

## Reshooting the Trailer & Screenshots

### Capturing Verification / Docs Screenshots
`VerifyShotsRunner` (`Scripts/App/VerifyShotsRunner.cs`) renders the title screen, campaign map, Vimy Ridge (with Forward+ shader probes and active spell/combat VFX), Passchendaele Bog, and Verdun Redoubt into `verify_shots/`.

```powershell
C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe --path . -- --capture-shots
Copy-Item "verify_shots\*.png" "docs\images\" -Force
```

Other capture flags wired in `Scripts/App/GameStateNode.cs`:
`--capture-screenshots`, `--capture-battle-video`, `--capture-showcase-video`, `--capture-playtest-review`, `--capture-extended-showcase`, `--capture-procedural-review`, and `--capture-full-game-showcase`.

### Reshooting Gameplay / Trailer Footage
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

---

## Project Architecture & Repo Map

Simulation code under `Scripts/Core` and simulation classes in `Scripts/Campaign`, `Scripts/Battle`, and `Scripts/Magic` **never reference `Godot.*`**. This keeps all rules fast, deterministic, and unit-testable in `Tests/OverTheVeil.Tests.csproj`.

```mermaid
flowchart TD
    subgraph PureCS["Pure C# Simulation (No Godot.*)"]
        Core[Scripts/Core\nUnitRoster, Resources, BattleHandoff, WarCalendar]
        CampSim[Scripts/Campaign\nCampaignSim, EconomyManager, ProvinceManager, SaveSlots]
        BatSim[Scripts/Battle\nBattleSim, BattleAi, ArtillerySystem, PlaytestRunner]
        MagicSim[Scripts/Magic\nSpellBook, AetherPool]
    end

    subgraph Presentation["Godot 4.8 Presentation & App"]
        App[Scripts/App\nGameStateNode, SceneRouter, VerifyShotsRunner, TrailerShotRunner]
        CampView[Campaign Views\nCampaignScreen, CampaignView, EuropeTerrainBuilder]
        BatView[Battle Views\nBattleScreen, RegimentView, TrenchBuilder, CombatVfx]
        UI[Scripts/UI\nWarRoomTheme, MainMenu, FieldManualModal]
    end

    Core --> CampSim
    Core --> BatSim
    Core --> MagicSim
    MagicSim --> BatSim
    App --> CampView
    App --> BatView
    App --> UI
    CampView -. reads state .-> CampSim
    BatView -. reads state .-> BatSim
    BatView -. reads state .-> MagicSim
```

```text
Over the Veil/
├── project.godot              # Godot 4.8 .NET project config (Forward+, 1600×900)
├── OverTheVeil.csproj         # C# / .NET 10 game project
├── Scenes/                    # MainMenu.tscn, Campaign.tscn, Battle.tscn, Playtest.tscn
├── Scripts/
│   ├── Core/                  # Pure C# enums, UnitRoster, ResourceBundle, BattleHandoff
│   ├── Campaign/              # Turn-based Europe 1914 sim + Godot campaign views
│   ├── Battle/                # Real-time trench battle sim + Playtest/ + Godot 3D views
│   ├── Magic/                 # SpellBook, AetherPool + SpellVfx
│   ├── App/                   # GameStateNode, SceneRouter, VerifyShotsRunner, TrailerShotRunner
│   └── UI/                    # Shared WarRoomTheme, modals, menus
├── Tests/                     # Pure C# unit test suite (OverTheVeil.Tests.csproj)
├── Tools/                     # AssetPipeline/, Trailer/ (reshoot.ps1), build_tutorial_video.py
└── docs/                      # PROGRESS.md, CODEMAP.md, images/ (README screenshots)
```
