# Architecture & Systems

Simulation code under `Scripts/Core` and simulation classes in `Scripts/Campaign`, `Scripts/Battle`, and `Scripts/Magic` **never reference `Godot.*`**. All rules remain deterministic, fast, and unit-testable in `Tests/OverTheVeil.Tests.csproj`.

---

## Pure C# Simulation vs. Godot Presentation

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

---

## Campaign ↔ Battle Loop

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

---

## Repository Map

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
├── tech/                      # Developer documentation (Docsify)
└── docs/                      # PROGRESS.md, CODEMAP.md, images/ (screenshots)
```

---

## Save Format & Compatibility

- **`SaveSlots`** manages `campaign_autosave.json`, `campaign_autosave_previous.json`, and 3 manual slots (`campaign_save.json`, `campaign_save_2.json`, `campaign_save_3.json`).
- New `CampaignPersistence` fields must include safe defaults so older saves remain loadable.
