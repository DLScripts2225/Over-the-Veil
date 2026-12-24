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

    private static readonly Core.BattleRulesConfig Rules = new();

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
                "• Left-Click City (Model or Label): Deselects the active army and opens the bottom Province & City panel. City labels stay clickable even when an army is garrisoned inside. Signs under a name show the victory points for taking it (star), its fort (red: shot down), unrest, and what you are building and recruiting there.\n" +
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
            ("How the War Is Won",
                $"• {Campaign.CampaignSim.VictoryRule}\n" +
                "• Only cities that belonged to the enemy at the start give points. Losing one again takes its points away.\n" +
                "• A side with no cities and no armies left has lost at once."),
            ("Movement, Terrain & Fatigue",
                "• Movement Points (MP) & Ring: Each army has 14 MP per turn (Fresh → Winded → Exhausted). The gold line on the ground shows how far the selected army can still go this turn, over roads, mountains and the Channel; ground beyond it is darker. Red circles show where enemy armies would stop you.\n" +
                "• Territory: Blue ground belongs to the Entente, red and orange to the Central Powers. The dark line between them is the front.\n" +
                "• Strict Turn Cap: Right-clicking beyond your remaining MP marches up to the exact turn limit and marks the army Exhausted until you End Turn to rest.\n" +
                "• Terrain Costs: Road/Rail (0.65x), Plains (1.0x), Forest (1.55x), Hills (1.75x), River (2.25x), Mountain (3.20x), Sea Lanes (0.85x).\n" +
                $"• Tired Armies: Winded men fight {(1f - Rules.WindedDamageMult) * 100f:0}% weaker and exhausted men {(1f - Rules.ExhaustedDamageMult) * 100f:0}%. They also march slower and lose heart sooner. Attackers suffer most.\n" +
                "• Resting: End Turn restores full MP (80% in hostile territory with 4% attrition; 85% during a Food deficit)."),
            ("Zone of Control, Capture & Resupply",
                "• Zone of Control (ZoC): Moving within 2.6 units of an enemy army triggers an immediate Battle Clash.\n" +
                "• City Capture: Every enemy city has a garrison of 3 to 5 regiments, even with no army in it. An army standing in its own city fights beside the garrison. Beat them to take the city.\n" +
                $"• Field Actions: While in friendly territory, armies can Reinforce Damaged Regiments (up to 1/{Campaign.CampaignSim.TurnsToRebuildRegiment} of full strength per turn) and resupply Carried Munitions. Nearby friendly armies can Merge."),
            ("Two Armies in One Attack",
                $"• A second army within {Campaign.AttackSupport.Radius:0} units of the battle that can still march there joins your attack, up to {Campaign.AttackSupport.MaxRegiments} regiments in all. The first {Campaign.Army.MaxRegiments} start in the trenches; call up the rest under Reinforcements.\n" +
                "• Move the second army close first and keep some of its march. It shares the losses, is tired afterwards and goes back to where it stood. The switch above the buttons leaves it out.\n" +
                "• The enemy does the same. Defenders get no second army, but a city's garrison fights beside the army standing in it."),
            ("Before a Battle",
                "• Take Command: Launches the 3D tactical trench battle with your carried Munitions.\n" +
                $"• Aether for Battle: An army you command yourself can bring a third of your campaign Aether, at most {Campaign.CampaignSim.MaxAetherForBattle}. Each point becomes {Campaign.CampaignSim.BattleAetherPerCampaignAether:0.0} for spells. Turn it off with the switch above the buttons.\n" +
                "• Auto-Resolve: Resolves the clash at once by the odds shown, and costs no Aether.\n" +
                "• Call Off the Attack: Pulls the attacking army back to its pre-march position.")
        }),
        ("4. Battles & Artillery", new[]
        {
            ("How a Battle Is Won",
                "• Sectors decide, not kills. There are three front sectors and a command trench behind them.\n" +
                "• The attacker wins with two front sectors, with the command trench, or when every defender is dead or broken.\n" +
                $"• The defender wins when the attacker's momentum runs out, when the attackers stay broken for {Rules.RallyGraceSeconds:0} seconds, or after {Rules.StalemateTimerSeconds / 60f:0} minutes.\n" +
                $"• Taking a sector: have more squads in it than the enemy for {Rules.FrontSectorCaptureSeconds:0} seconds ({Rules.CommandTrenchCaptureSeconds:0} for the command trench). As many defenders as attackers stop the count. Guns, tanks and the Golem cannot take or hold ground, but a Golem defending a sector stops the count until it has lost half its health.\n" +
                $"• Momentum falls with every attacker lost. The first capture of each front sector gives back {Rules.BreakthroughRefundRatio * 100f:0}% of it.\n" +
                "• Attacking: shell one sector with your squads' mortars, then send everyone there at once. A charge along the whole line usually fails.\n" +
                "• Defending: stay in the trenches, and use mortars and spells on the enemy as they come near. Only sitting still usually loses."),
            ("Unit Selection & Formations",
                "• Left-Click / Drag Marquee Box to select squads; Shift+Click toggles; Double-Click selects all squads of the same type.\n" +
                "• Control Groups: Ctrl+1..9 saves a group; 1..9 recalls it.\n" +
                "• Right-Click: Move to ground, attack enemy squad, garrison friendly trench, or assault enemy trench.\n" +
                "• Shift + Right-Click: Advance and engage. The squads halt to fight whoever comes within good range, then go on.\n" +
                "• Order Markers: Pale ring for open ground, brass parapet for cover with a dot for every man, amber bracket for advance and engage, crimson crosshair and dashed line for fire on a squad, crossed blades for a charge.\n" +
                "• Right-Click + Drag: Sets custom formation width and facing direction.\n" +
                "• Cover: Before you right-click, each squad's new place shows how much less harm rifles would do there: red in the open, amber for light cover, green for good cover. The label at the cursor adds the figure for shells.\n" +
                $"• Shell Holes: Riflemen sent into one lie and kneel around its rim and suffer {(1f - Rules.ShellHoleRifleDamageMult) * 100f:0}% less from rifles and half as much from shells. Woods and walls take off {(1f - Rules.WoodsRifleDamageMult) * 100f:0}% more. Trenches and pillboxes are best."),
            ("Flanking",
                $"• Why: Fire from the side does {(Rules.FlankDamageMult - 1f) * 100f:0}% more harm, from behind {(Rules.RearDamageMult - 1f) * 100f:0}% more. It passes every cover but a pillbox's and soon breaks the men's nerve.\n" +
                "• How: It takes two squads. Men turn to face a lone attacker, but in a trench under fire from the front they cannot turn. Pin them with one squad and send another round.\n" +
                $"• Along the Trench: From ground you have taken, fire along the line at the next garrison. Even when it faces you, its trench protects only {Rules.EnfiladeCoverShare * 100f:0}% as well.\n" +
                "• Signs: \"Flanks...\" under the cover figure means the squad would hit that enemy from the side at its new place. \"Flanked\" on a badge means the squad is being hit that way now.\n" +
                "• Defending: Shoot the squad that is going round, or send a reserve at it. Your neighbouring trenches have the best view of it."),
            ("Tactical Pause, Trench Warfare & Stances",
                "• Start Paused: Every trench battle begins in Tactical Pause. Issue move, garrison, assault, and mortar orders freely — ground lines and markers preview all queued plans. Press SPACE or click PLAY to begin.\n" +
                "• Stances: Hold Fire, Dug-In (defensive cover), Charge, Fall Back, and Over the Top! (vaults parapets to assault forward).\n" +
                "• Trench Damage: Shells wear trenches down, held or empty, until they are blown in and useless. A squad left in peace in a damaged trench repairs it; Tempest Sappers and Iron Hex squads work twice as fast. A blown-in trench or a broken pillbox cannot be repaired during the battle."),
            ("Frontline Mortars & Smoke Vision",
                "• Frontline Mortars (Infantry Squads): Press Q for Explosive Mortar (hurts and pins everyone near the blast) or E for Smoke Mortar (dense billowing smoke cloud).\n" +
                $"• Smoke Grenades (Attacking Infantry): Press G, then click within {Rules.SquadSmokeRange:0} metres. Each squad has {Rules.SquadSmokeCharges}; a cloud lasts {Rules.SquadSmokeDuration:0} seconds and covers less than a mortar's. From a little too far, the squad walks up first.\n" +
                "• Smoke Cover Rules: Defenders shooting through smoke suffer ~80% loss of fire and broken long-range targeting, while advancing attackers retain strong effectiveness against known trench positions."),
            ("Heavy Artillery Batteries",
                "• Gun Escort: Every battery brings a small squad of line infantry. It fights and holds ground like any other squad, and is gone after the battle.\n" +
                "• Batteries: Light Field Gun (10 shells a salvo), Trench Mortar (14 shells, can breach trenches), Heavy Howitzer (22 shells, can breach trenches).\n" +
                "• Firing: Select a battery, then press One spot, Creeping or Smoke. Selecting it alone never fires; right-click moves it.\n" +
                "• Point Fire: Left-click target. Creeping Barrage / Smoke Barrage: Left-click and drag a barrage corridor. Right-Click or Esc cancels.")
        }),
        ("5. The Veil & Spells", new[]
        {
            ("Aether & Supernatural Units",
                $"• Aether in Battle: Starts at {Magic.AetherPool.Starting:0} of {Magic.AetherPool.MaxAether:0}, plus what you bring from the campaign. It grows by {Magic.AetherPool.PassivePerSecond:0.0} a second, and by {Battle.BattleSim.AetherPerSectorPerSecond:0.00} more for each sector you hold.\n" +
                $"• The Fallen: Each man you lose gives {Magic.AetherPool.PerManLost:0.0} Aether ({(Magic.AetherPool.ConscriptionMult - 1f) * 100f:0}% more with Mass Conscription), each enemy who falls {Magic.AetherPool.PerEnemyKilled:0.0}.\n" +
                "• Veil Regiments: Templars of the Marne (warded shock), Mistwalkers (concealed skirmish), Iron Hex Sappenpanzer (armored assault), Prague Golem (heavy siege), Mud-Dead (attrition-resistant)."),
            ($"Faction Veil Spells ({Magic.SpellBook.All.Count} Total)",
                string.Concat(Magic.SpellBook.All.Select(s => $"• {s.Name} ({Core.NationInfo.DisplayName(s.Nation)}, {s.AetherCost:0} Aether): {s.ShortDesc}.\n")) +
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
