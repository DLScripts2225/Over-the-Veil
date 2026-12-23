using Godot;

namespace OverTheVeil.UI;

/// <summary>
/// Tabbed Field Manual modal with ScrollContainer panels covering Controls,
/// Economy &amp; Cities, Armies &amp; Campaign Combat, Trench Battles &amp; Artillery, and The Veil.
/// </summary>
public partial class FieldManualModal : Control
{
    private readonly List<Button> _tabButtons = new();
    private readonly VBoxContainer _contentBox = new();
    private ScrollContainer _scroll = null!;
    private int _activeTab;

    public event Action? Closed;

    private static readonly (string Title, (string Heading, string Body)[] Sections)[] Tabs =
    {
        ("1. Controls & Map", new[]
        {
            ("Camera & Seamless Map Zoom",
                "• Pan: W / A / S / D, Arrow Keys, or move cursor to the screen edge.\n" +
                "• Rotate: Q / E or hold Middle Mouse Button and drag horizontally.\n" +
                "• Zoom: Scroll Wheel smoothly transitions between the high-altitude Strategic Political Map (zoom 72) and the sculpted 3D Terrain View (zoom 12).\n" +
                "• Minimap: Left-click or drag on the top-right minimap to jump the camera."),
            ("Campaign Mouse Controls (Total War Style)",
                "• Left-Click Friendly Army: Selects that army and displays its Movement Points (MP) ring. Marks on its plate show size (1 Detachment, 2 Division, 3 Corps, 4 Field Army); the number is its strength and the bar its men left.\n" +
                "• Left-Click City (Model or Label): Deselects the active army and opens the bottom Province & City panel. City labels stay clickable even when an army is garrisoned inside. Signs under a name show its fort (red: shot down), unrest, and what you are building and recruiting there.\n" +
                "• Left-Click Enemy Army: Inspects only — Left-Click NEVER moves your army.\n" +
                "• Left-Click Empty Ground: Deselects the active army and closes the Province panel.\n" +
                "• Right-Click (with friendly army selected): Marches to terrain, enters/captures a city, or intercepts/attacks an enemy army."),
            ("Turns, Report & Keys",
                "• The row under the top bar holds your armies: green bar men, blue bar how far they can still march. Click one to go there; spent armies are dim.\n" +
                "• End turn says how many armies can still march. The report under the map then tells what the turn brought. Click a line to go there.\n" +
                "• Keys: Tab next army that can march, Space back to the selected army or city, Enter end turn, F1 this manual, WASD move, Q and E turn."),
            ("Layered Esc Key",
                "• If a modal (Quick-Start, Field Manual, Pause Menu, Battle Prompt) is open → closes it.\n" +
                "• Else if the turn report is open → puts it away.\n" +
                "• Else if an army is selected or the Province panel is open → deselects / closes it.\n" +
                "• Else (nothing selected) → opens the Pause / Game Menu.")
        }),
        ("2. Economy & Cities", new[]
        {
            ("Resources (5-Resource + Aether)",
                "• Treasury: Pays for buildings, recruitment, and army upkeep (12% of each regiment's price a turn, at least 10).\n" +
                "• Food: Feeds armies (6 to 10 a turn for each living regiment). A Food deficit inflicts 8% model attrition per turn across your armies.\n" +
                "• Coal & Steel: Raw industrial material for construction and Munitions conversion.\n" +
                $"• Munitions: Converted from Coal & Steel by Munitions Plants; resupplies armies in friendly territory (+45/turn up to {Campaign.Army.MaxCarriedMunitions}) for battle artillery.\n" +
                $"• Manpower: Required to recruit regiments. Dropping below {Campaign.EconomyManager.ManpowerOverdraftThreshold} Manpower reduces industrial Coal/Munitions output to 75%.\n" +
                "• Aether: Arcane Veil energy harvested by Aether Sanctums and Veil Sanction edicts."),
            ("Capitals vs. Minor Settlements",
                $"• Provincial Capitals (6 building slots): Barracks, Munitions Plant ({Spec(Campaign.BuildingType.MunitionsPlant).CoalToMunitionsInput} Coal → {Spec(Campaign.BuildingType.MunitionsPlant).MunitionsOutput} Munitions), Rail Hub, Field Hospital, Civic Ministry (+{Spec(Campaign.BuildingType.CivicPropaganda).PublicOrderBonus} Public Order), Fortifications, Aether Sanctum (+{Spec(Campaign.BuildingType.AetherSanctum).PerTurnYield.Aether} Aether).\n" +
                "• Major Cities (4 building slots): as towns, plus Fortifications and Field Hospital.\n" +
                $"• Towns (2 building slots): Barracks, Farmstead (+{Spec(Campaign.BuildingType.Farmstead).PerTurnYield.Food} Food), Coal & Iron Mine (+{Spec(Campaign.BuildingType.CoalIronMine).PerTurnYield.CoalSteel} Coal & Steel), Steel Foundry (+{Spec(Campaign.BuildingType.SteelMill).PerTurnYield.CoalSteel} Coal & Steel), Trade Port (coastal cities only).\n" +
                "• Queues: Click a city to queue buildings (up to Lv3) or recruit regiments into the garrison / nearest friendly army.\n" +
                "• Shelled Forts: Guns that assault a city knock down part of its fort, which then fights at a lower level, whoever holds it. It mends 10% a turn, or 50% a turn if you pay for repairs in the city panel."),
            ("Tax Rates, Public Order & Edicts",
                "• Tax Rates: Low (0.75x Treasury, +Public Order), Normal (1.0x), High (1.30x Treasury, lowers Public Order).\n" +
                "• Public Order (0–100): Stabilized by Civic Ministries, Field Hospitals, and Fortifications.\n" +
                "• Provincial Edicts (require controlling every city in the province):\n" +
                string.Join("\n", Enum.GetValues<Campaign.ProvincialEdict>().Skip(1).Select(e => "   " + Campaign.EdictCatalog.Get(e).Describe())))
        }),
        ("3. Armies & Campaign", new[]
        {
            ("Movement, Terrain & Fatigue",
                "• Movement Points (MP) & Ring: Each army has 14 MP per turn (Fresh → Winded → Exhausted). The gold line on the ground shows how far the selected army can still go this turn, over roads, mountains and the Channel; ground beyond it is darker. Red circles show where enemy armies would stop you.\n" +
                "• Territory: Blue ground belongs to the Entente, red and orange to the Central Powers. The dark line between them is the front.\n" +
                "• Strict Turn Cap: Right-clicking beyond your remaining MP marches up to the exact turn limit and marks the army Exhausted until you End Turn to rest.\n" +
                "• Terrain Costs: Road/Rail (0.65x), Plains (1.0x), Forest (1.55x), Hills (1.75x), River (2.25x), Mountain (3.20x), Sea Lanes (0.85x).\n" +
                "• Resting: End Turn restores full MP (80% in hostile territory with 4% attrition; 85% during a Food deficit)."),
            ("Zone of Control, Capture & Resupply",
                "• Zone of Control (ZoC): Moving within 2.6 units of an enemy army triggers an immediate Battle Clash.\n" +
                "• City Capture: Every enemy city has a garrison of 3 to 5 regiments, even with no army in it. An army standing in its own city fights beside the garrison. Beat them to take the city.\n" +
                $"• Victory: Capture {Campaign.CampaignSim.VictoryPointsRequired} Victory Points of enemy cities, take {Campaign.CampaignSim.EnemyCapitalsRequired} enemy capitals, or eliminate the enemy. Otherwise the side with more captured Victory Points wins on turn {Campaign.CampaignSim.MaxTurns}.\n" +
                $"• Field Actions: While in friendly territory, armies can Reinforce Damaged Regiments (up to 1/{Campaign.CampaignSim.TurnsToRebuildRegiment} of full strength per turn) and resupply Carried Munitions. Nearby friendly armies can Merge."),
            ("Before a Battle",
                "• Take Command: Launches the 3D tactical trench battle with your carried Munitions.\n" +
                "• Auto-Resolve: Resolves the clash immediately based on force strength.\n" +
                "• Call Off the Attack: Pulls the attacking army back to its pre-march position.")
        }),
        ("4. Battles & Artillery", new[]
        {
            ("Unit Selection & Formations",
                "• Left-Click / Drag Marquee Box to select squads; Shift+Click toggles; Double-Click selects all squads of the same type.\n" +
                "• Control Groups: Ctrl+1..9 saves a group; 1..9 recalls it.\n" +
                "• Right-Click: Move to ground, attack enemy squad, garrison friendly trench, or assault enemy trench.\n" +
                "• Right-Click + Drag: Sets custom formation width and facing direction."),
            ("Tactical Pause, Trench Warfare & Stances",
                "• Start Paused: Every trench battle begins in Tactical Pause. Issue move, garrison, assault, and mortar orders freely — ground lines and markers preview all queued plans. Press SPACE or click PLAY to begin.\n" +
                "• Stances: Hold Fire, Dug-In (defensive cover), Charge, Fall Back, and Over the Top! (vaults parapets to assault forward).\n" +
                "• Trench Damage: Shells wear trenches down, held or empty, until they are blown in and useless. A squad left in peace in a damaged trench repairs it; Tempest Sappers and Iron Hex squads work twice as fast. A blown-in trench or a broken pillbox cannot be repaired during the battle."),
            ("Frontline Mortars & Smoke Vision",
                "• Frontline Mortars (Infantry Squads): Press Q for Explosive Mortar (hurts and pins everyone near the blast) or E for Smoke Mortar (dense billowing smoke cloud).\n" +
                "• Smoke Cover Rules: Defenders shooting through smoke suffer ~80% loss of fire and broken long-range targeting, while advancing attackers retain strong effectiveness against known trench positions."),
            ("Heavy Artillery Batteries",
                "• Batteries: Light Field Gun (10 shells a salvo), Trench Mortar (14 shells, can breach trenches), Heavy Howitzer (22 shells, can breach trenches).\n" +
                "• Point Fire: Left-click target. Creeping Barrage / Smoke Barrage: Left-click and drag a barrage corridor. Right-Click or Esc cancels.")
        }),
        ("5. The Veil & Spells", new[]
        {
            ("Aether & Supernatural Units",
                "• Aether Pool (Battle): Starts at 25 of 100, regenerates +2.2/sec passively, and harvests +1.4 Aether per fallen model (+25% bonus with Mass Conscription).\n" +
                "• Veil Regiments: Templars of the Marne (warded shock), Mistwalkers (concealed skirmish), Iron Hex Sappenpanzer (armored assault), Prague Golem (heavy siege), Mud-Dead (attrition-resistant)."),
            ("Faction Veil Spells (8 Total)",
                "• France: Aegis Sigil (25 Aether, shields allies, half the harm) | Solar Flare (20 Aether, blinds & suppresses enemies).\n" +
                "• Britain: Spectral Mist (22 Aether, conceals advancing allies) | Arc Tempest (30 Aether, chain lightning that pierces armour).\n" +
                "• Germany: Viridian Barrage (28 Aether, corrosive green-fire hazard) | Iron Hex Surge (24 Aether, runic armor + suppression immunity).\n" +
                "• Austria-Hungary: Raise the Mud-Dead (30 Aether, replenishes fallen models) | Dread Toll (22 Aether, drains enemy morale).\n" +
                "• Casting: Click a spell button, then Left-Click the target area (Right-Click or Esc cancels).")
        }),
    };

    private static Campaign.BuildingSpec Spec(Campaign.BuildingType type) => Campaign.BuildingCatalog.Get(type);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;

        var backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.04f, 0.06f, 0.74f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var panel = new PanelContainer();
        panel.SetAnchorsPreset(LayoutPreset.FullRect);
        panel.AnchorLeft = 0.08f;
        panel.AnchorRight = 0.92f;
        panel.AnchorTop = 0.07f;
        panel.AnchorBottom = 0.93f;
        UiKit.StylePanel(panel, WarRoomTheme.FrameKind.Brass, padH: 18, padV: 14);
        AddChild(panel);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 10);
        panel.AddChild(root);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 12);
        root.AddChild(header);

        var title = UiKit.MakeLabel("FIELD MANUAL — OVER THE VEIL", 24, UiKit.Parchment, HorizontalAlignment.Left);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);

        var closeBtn = UiKit.MakeButton("Close (Esc)", Close, 140);
        closeBtn.CustomMinimumSize = new Vector2(140, 36);
        closeBtn.AddThemeFontSizeOverride("font_size", 14);
        closeBtn.FocusMode = FocusModeEnum.None;
        header.AddChild(closeBtn);

        var tabBar = new HBoxContainer();
        tabBar.AddThemeConstantOverride("separation", 8);
        root.AddChild(tabBar);

        for (int i = 0; i < Tabs.Length; i++)
        {
            int idx = i;
            var btn = UiKit.MakeButton(Tabs[i].Title, () => SelectTab(idx), 150);
            btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            btn.CustomMinimumSize = new Vector2(0, 36);
            btn.AddThemeFontSizeOverride("font_size", 13);
            btn.FocusMode = FocusModeEnum.None;
            tabBar.AddChild(btn);
            _tabButtons.Add(btn);
        }

        _scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        root.AddChild(_scroll);

        _contentBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _contentBox.AddThemeConstantOverride("separation", 12);
        _scroll.AddChild(_contentBox);

        SelectTab(0);
    }

    public void Open(int initialTab = 0)
    {
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        SelectTab(Math.Clamp(initialTab, 0, Tabs.Length - 1));
    }

    public void Close()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        Closed?.Invoke();
    }

    private void SelectTab(int index)
    {
        _activeTab = index;
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            var btn = _tabButtons[i];
            btn.Disabled = false;
            UiKit.StyleParchmentButton(btn, active: i == index);
        }

        foreach (Node c in _contentBox.GetChildren()) c.QueueFree();

        foreach (var (heading, body) in Tabs[_activeTab].Sections)
        {
            var h = UiKit.MakeLabel(heading, 18, UiKit.Veil.Lightened(0.35f), HorizontalAlignment.Left);
            h.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _contentBox.AddChild(h);

            var b = UiKit.MakeLabel(body, 15, UiKit.Parchment, HorizontalAlignment.Left);
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _contentBox.AddChild(b);
        }

        _scroll.ScrollVertical = 0;
    }
}
