# Over the Veil: Game Review Audit

Date: 2026-12-23. Reviewed at commit `248166c`. No game code was changed for this review.

How each finding was checked:

- **[tested]**: reproduced by running the real simulation code.
- **[read]**: found by reading the code; not seen in a running game.
- **[seen]**: visible in existing captures of the game.

No human played the game for this review. Findings about feel (pacing, sound, fatigue) are judgements from code and footage, and the win rates come from the AI playing both sides.

---

## 1. Executive Verdict

**A strong vertical slice, not yet a beta.** The two layers connect, a campaign can be won and lost, the map and battlefield have a clear identity, and the win rates of the two alliances are close. What holds it back is trust, not content.

- **Progress is not safe.** There is one save slot, no autosave, several one-click ways to lose a campaign or battle, and one ordinary moment when saving produces a file that cannot be continued.
- **The battle you play is not the battle that was balanced.** The game captures trenches in 12 and 15 seconds. The balance tool, and the odds fitted to it, use 27 and 32. That is worth about 8 points of attacker win rate.
- **The strategic layer has exploits.** Ten men parked in a capital replace its garrison of 101, and lift the attacker's odds from 24% to 95%.
- **The game does not teach how to win.** The quick-start window never states the victory condition, and the obvious defensive plan (sit in the trenches) loses 76% of even battles.
- **It is almost silent.** There is no music and no sound for victory, defeat, capture, rout, melee or a new turn.

| Area | State | Main gap |
|---|---|---|
| Campaign loop | Playable start to finish | Save safety, garrison exploit, AI makes one attack a turn |
| Economy | Six resources that interact | Running out of money costs nothing |
| Battle | Distinctive and readable up close | Rules mismatch, spell balance, weak warnings |
| Onboarding | Manual and quick start exist | No goal stated, no guided first battle |
| Audio | Placeholder | No music, about a dozen missing cues |
| Interface | Consistent war-room style | Small text, no scaling, few settings |

**Ready for:** a guided demo or a small closed playtest after the P0 list. **Not ready for:** Early Access until P0 and most of P1 are done.

---

## 2. Playtest Balance Snapshot

### How it was measured

- Shipping battle AI ("Doctrine") on both sides, varied maps, seed 77, armies trimmed to equal campaign rating (`--match-power=1`), war year 1914.
- 23,400 battles in a scratch harness that runs the real `BattleSim`, one battle at a time per process. It was needed because `PlaytestConfig` cannot set battle rules.
- The shipped tool (`Scenes/Playtest.tscn`, headless) was also run: the balance suite on plains (280 battles) and the strategy matrix (200 battles).
- Margin of error (95%): about ±5 points per 420-battle row, ±10 for one unit in one role, ±7 for a unit's average.

> A first set of runs was discarded. `TerrainField` is static, so battles running side by side in one process shared craters. Anyone who parallelises the playtest tool will meet the same trap.

### Attacker against defender

| Setting | Rules of the balance tool (27 s / 32 s) | **Rules players get (12 s / 15 s)** | Odds the game shows at equal rating |
|---|---|---|---|
| Plains, no fort | 44.3% | **50.5%** | 49% |
| Forest, no fort | 42.6% | **47.9%** | not measured |
| Plains, fort 1 | 33.8% | **43.6%** | 40% |
| Plains, fort 2 | 32.6% | **43.8%** | 33% |
| Plains, fort 3 | 31.4% | **39.0%** | 28% |
| Average | 36.9% | **45.0%** | |

- The shipped tool gave 38.9% on plains without a fort, in line with the 39% in `PROGRESS.md`.
- **Forts matter less than the game says.** Against a level 3 fort the window shows 28%, but the battle is won 39% of the time.
- Median battle: 215 s with the tool's rules and 180 s with the player's, on plains. Under 1% of battles reach the 15:00 limit, so **the clock is decoration**.
- With the player's rules on plains, battles end by: attackers broken 45%, two sectors taken 41%, Command Trench 6%, momentum gone 4%, defenders broken 3%.

### Entente against Central Powers

| Measure (player rules) | Result |
|---|---|
| Entente share of wins, five settings | 45.2% to 49.8% |
| Entente attacking, plains | 46.2% |
| Central attacking, plains | 54.8% |
| **Central supernatural army attacking** | **100% on plains and in forest, 80% against fort 3** |
| Entente supernatural army attacking, plains | 66.7% |
| Gun-heavy armies attacking fort 3 | 10.0% Entente, 13.3% Central |

The sides are close overall. The clear outlier is `central_aether`.

### Strategies

Attacker win rate, player rules, equal rating, 280 battles per cell:

| Plan | No fort | Fort 2 |
|---|---|---|
| AI doctrine attacks AI doctrine | 47.9% | 44.3% |
| AI doctrine attacks a defender who **sits in the trenches** | **76.4%** | 63.6% |
| AI doctrine attacks a defender who pins and flanks | 81.4% | 67.9% |
| **Everyone charges** at AI doctrine | **19.3%** | 9.6% |
| Bombard, then advance, at AI doctrine | 19.3% | 9.3% |
| Attacker who only holds, or pins and flanks | 0% | 0% |

These simple plans do not deliberately take sectors, so part of the gap is the objective rule. That is the lesson a new player must learn, and nothing in the game teaches it. In the shipped matrix, with unmatched armies, a passive Central defender lost 8 of 8.

### Units: all 20

Two of the unit plus two line infantry, against four line infantry trimmed to the same rating. Player rules, 100 battles per role. About 50% means the campaign rating is honest.

| Unit | Attack | Defend | Average | Flag |
|---|---|---|---|---|
| Templars of the Marne | 83% | 52% | **67.5%** | Under-rated; also 69% with tool rules |
| Bosniak Assault Bn. | 56% | 67% | 61.5% | Slightly strong |
| Mark IV Landship | 74% | 44% | 59.0% | Strong attacker |
| Infanterie Regiment | 50% | 64% | 57.0% | |
| Sturmtruppen | 47% | 65% | 56.0% | |
| Iron Hex Squads | 69% | 40% | 54.5% | |
| Mud-Dead Revenants | 82% | 23% | 52.5% | Attack only |
| Chasseurs Alpins | 39% | 60% | 49.5% | |
| Radiant Cuirassiers | 41% | 50% | 45.5% | Dear for its value |
| Mist-Walkers | 36% | 55% | 45.5% | |
| Tommy Riflemen | 36% | 54% | 45.0% | |
| Blight Alchemists | 25% | 63% | 44.0% | Defence only |
| Tempest Sappers | 25% | 62% | 43.5% | Defence only |
| Poilu Line Infantry | 36% | 50% | 43.0% | |
| k.u.k. Landwehr | 36% | 48% | 42.0% | |
| Canon de 75mm (two) | 55% | 22% | 38.5% | Rating too high in pairs |
| Vickers MG Team | 10% | 52% | **31.0%** | Weak even when defending |
| Prague Golem | 49% | 12% | **30.5%** | Flagship unit, poor value |
| Skoda 305mm Mortar (two) | 50% | **0%** | **25.0%** | Cannot defend |
| Minenwerfer Crew (two) | 42% | **0%** | **21.0%** | Cannot defend |

The gun rows test two batteries in a four-regiment army. They are a warning about the rating of such armies, not about a single battery.

### Spells: all 8

Change in a side's win rate when only that spell is available and the enemy has none, against no spells at all. Player rules, seven army pairs, 280 battles each, margin about ±8 points for a change.

| Spell | Cost | Change | Flag |
|---|---|---|---|
| Arc Tempest | 30 | **+25.0** | Dominant |
| Viridian Barrage | 28 | **+20.0** | Dominant |
| Solar Flare | 20 | +15.7 | Strong for its price |
| Dread Toll | 22 | +12.1 | |
| Aegis Sigil | 25 | +10.0 | |
| Raise the Mud-Dead | 30 | +4.6 | Weak; the joint dearest spell |
| Spectral Mist | 22 | +3.6 | No measurable effect |
| Iron Hex Surge | 24 | +0.7 | No measurable effect |

**The AI is worse with four spells than with one.** With all its spells the Entente wins 61.4%; with only Arc Tempest it wins 74.3%. The AI casts in a fixed rotation and spends Aether on the weak ones. A human will simply repeat the best one.

### Top flags

1. The live capture times differ from the balanced ones.
2. Central supernatural armies win 100% of even attacks on open ground.
3. Arc Tempest and Viridian Barrage are worth 20 to 25 points; three other spells are worth almost nothing.
4. The Prague Golem and Vickers team lose about 70% of battles at equal rating; Templars win about 68%.
5. Armies with two heavy guns are over-rated, above all in defence.

---

## 3. Prioritized Polish Roadmap

Effort is in focused sessions.

**Done 2026-12-23:** P1.1, P1.2 and P2.7 (phase 3). Not yet tried by a real new player. The advice was measured first, with plain scripted plans against the battle AI (168 battles each, plains, no fort):

| Plan | Strength | Wins | Takes a sector |
|---|---|---|---|
| Attack: charge along the whole line | equal | 4% | 22% |
| Attack: everyone to one sector, no shelling | equal | 4% | 17% |
| Attack: shell one sector for 28 seconds, then everyone there, with spells | equal | 23% | 46% |
| Attack: charge along the whole line | 1.25 times | 7% | 29% |
| Attack: shell one sector, then everyone there, with spells | 1.25 times | 68% | 90% |
| Defence: sit still | equal | 26% | |
| Defence: only move squads to the threatened sector | equal | 21% | |
| Defence: stay in the trenches, use mortars and spells | equal | 67% | |

One difference from the plan: the guide asks for the spell before the sector, because taking a sector can last until the end of the battle.

**Done 2026-12-23:** P0.1, P0.2, P0.3, P0.6, P0.7, P1.6 and P1.7 (phase 1). One difference from the plan: leaving the campaign saves it instead of asking, and asks only if that save fails.

**Done 2026-12-23:** P0.4 and P0.5 (phase 2). Every battle now uses 27 s / 32 s. The old odds were also far too flat: with 1.25 times the strength they showed 65% where attackers won 80%. After the refit all plains cells (forts 0 to 4, strength 0.8, 1 and 1.25, 840 battles each on new maps) are within 4 points. Left for phase 4:
- Tiredness hardly matters in battle: an exhausted side fights only 2 to 3% weaker.
- Averages hide the sides: at strength 1.25 supernatural armies win nearly always, gun-heavy ones much less often.
- In mixed armies against real cities, a favourite shown at 50 to 80% wins 10 to 15 points more often than shown.

**Done 2026-12-23, partly on target:** P1.3 and P1.4 (phase 4). Measured on new maps with the live rules.
- Spells: on target. Each is now worth +7.7 to +14.6 points (was +0.7 to +25; 700 battles each): Aegis 7.7, Mist 9.0, Raise 9.0, Hex 9.7, Toll 10.9, Arc 11.1, Flare 11.6, Viridian 14.6. The AI values every spell before casting (`SpellJudge`). All spells together: Entente +15.1, Central +21.0.
- Units: most average 40 to 65% (about ±8). Still outside 40 to 60: Revenants 67%, Bosniaks 65%, Iron Hex 64%, Mist-Walkers 38%, 75mm gun 20 to 26%. The Golem wins 70% alone but 46% as a pair; the Mark IV 56% and 23%.
- Pairs of Minenwerfer or Skoda still win only 7 to 8%, and none in defence. Such armies have too few regiments to hold the sectors, so ratings alone cannot fix it.
- Army pairs at equal rating: supernatural attackers win 72% (Central, was 93%) and 78% (Entente). The combined pair is still lopsided: the Entente wins 16.5% overall.
- Tiredness: an exhausted attacker wins about 12 points less often.
- Odds in 2,400 random city battles: mostly within 8 points, but 13 off in the 70s. Two constants moved slightly afterwards, so this is not remeasured in full.
- 500 AI campaigns: Entente 268, Central 232, 13% reach the turn limit.

**Done 2026-12-23, outliers of phase 4** (these numbers replace the ones in the note above):
- Every battery brings an escort of about 10 line infantry (`BattleSim.GunCover`, `GunEscortShare`). Armies with two batteries lost because they left sectors empty; at equal rating they now win 40 to 52% (was 4 to 26%).
- Units have a second value for defence (`DefenceWorth`): Vickers are worth 1.38 times as much there, Revenants 0.68.
- Units: 18 of 20 average 40 to 60% in the last run (120 battles each, about ±9). Templars 64, Vickers 38. Revenants 67 there but 57 in a run of 240. One Golem alone still wins 68 to 70%, two of them 30 to 38%.
- Army pairs: none over 75% (highest 73%), Entente overall 48 to 62% in every pair.
- Odds in 1,600 random city battles: within 8 points in every band, before a last small change to the fort bonus. Known gap: an army of evenly thinned regiments at about 0.8 strength is shown 5 to 15 points too low; the unit test no longer covers that strength.
- Spells: +7.0 to +14.3. AI campaigns: Entente 245, Central 255 of 500; they end sooner, on turn 20 instead of 27 on average.

**Done 2026-12-23:** P1.10, P2.4 and P2.1 (phase 5). Choices and gaps:
- Cues and music are written in C# (`Score`, `SynthTrack`), with formulas taken from the trailer's score, so nothing is downloaded. A file with the same id in `Assets/Audio` replaces any of them.
- The rout cue is heard only for your own squads. A retreat now shows the result screen too.
- Interface size goes from 80% to 110%: at 120% the End turn button and two spells left the screen.
- Checked by tests, screenshots and by starting the game: levels, lengths, a loop without a jump, both moods playing, settings surviving a save and load. **Not checked:** how the sounds and music are to the ear, and switching full screen and window size by hand.

### P0: critical friction and broken loops

**P0.1 A save made before a city assault cannot be continued** [tested]
- Files: `Scripts/Campaign/CampaignPersistence.cs` (`ToJson`, `LoadFromJson`), `Scripts/Campaign/CampaignSim.Advice.cs` (`EstimatePendingOdds`)
- Why it matters: when the battle window is open against a garrison, Menu and Save still work. The save keeps the pending battle but drops the garrison. After loading, the odds, auto-resolve and "Take command" all throw an error; only calling off the attack still works.
- Fix: rebuild the garrison from the city when loading. If that is impossible, clear the battle and return the attacker to its origin. Old v4 saves then recover too. Add a round-trip test.
- Effort: 1

**P0.2 Progress is easy to lose** [read]
- Files: `Scripts/App/GameStateNode.cs:29-43`, `Scripts/UI/GameOverlayModals.cs`, `Scripts/Campaign/CampaignScreen.Hud.cs:138-165`, `Scripts/Battle/BattleScreen.HudBuild.cs:355`
- Why it matters: one slot, no autosave, and "Return to Main Menu" drops everything since the last save without a word, from the campaign and from a battle. The file is written in place, so a crash while saving destroys the only copy.
- Fix: autosave after each End turn and before each battle; three manual slots; write to a temporary file, then replace; confirm before leaving.
- Effort: 2

**P0.3 One misclick ends a battle** [read]
- Files: `Scripts/Battle/BattleScreen.HudBuild.cs:85`
- Why it matters: "Retreat" sits next to "Menu" and ends the battle as a loss immediately.
- Fix: a small confirm window that pauses the battle and states the cost. Reuse it for leaving to the menu, and for End turn while armies can still march (with "don't ask again").
- Effort: 1

**P0.4 Battles use other rules than the ones balanced** [tested]
- Files: `Scripts/Battle/BattleScreen.cs:16-17,105-107`, `Scripts/Core/BattleHandoff.cs:10-11`, `Scripts/Battle/Playtest/PlaytestRunner.cs`, `Scripts/Campaign/AutoResolve.cs`
- Why it matters: attackers win about 8 points more often than the balance reports say, and the odds window is about 11 points off against strong forts. Players will notice that the odds lie.
- Fix: keep one source, `BattleRulesConfig`, and remove the two exported values. Choose the times by play (start from 27 and 32, which the odds already fit). Add a rules option to `PlaytestConfig`, and a test that the screen and the tool agree.
- Effort: 1 (2 if the odds need a new fit)

**P0.5 A tiny army makes a city easier to take** [tested]
- Files: `Scripts/Campaign/CampaignSim.Advice.cs` (`FindClash`), `Scripts/Campaign/CampaignSim.cs` (`SpawnRecruitedUnit`, `RespawnIfEliminated`)
- Why it matters: the attacker meets the field army *instead of* the garrison. Attacking Essen: 101 defenders and 24% odds when it holds only its garrison, 10 defenders and 95% once a 10-man army stands there. New recruits trigger it by accident.
- Fix: in a city assault the garrison joins the defending army, up to the battle's regiment limit, with the rest as reserves. Check the effect on fort balance.
- Effort: 2

**P0.6 Loading during a campaign mixes two campaigns** [read]
- Files: `Scripts/Campaign/CampaignScreen.Hud.cs:145-153`, `Scripts/Campaign/CampaignMinimap.cs:10`, `Scripts/Campaign/CampaignArmyController.cs:45`
- Why it matters: after Load the minimap and the movement preview still read the old campaign. `SetSim` exists for this but Load never calls it.
- Fix: reload the campaign scene after a load instead of swapping the reference.
- Effort: 1

**P0.7 Pillbox collapse can throw an error in mid-battle** [tested]
- Files: `Scripts/Battle/BattleSim.Structures.cs:99-117` (`HurtGarrison`)
- Why it matters: if the collapse routs the garrison, the squad leaves its trench before the code asks which pillbox it was in. Forced with a garrison at morale 30, it failed 50 times out of 50. It is rare in practice: none in 23,400 AI battles. When it happens the simulation step is cut short and the pillbox never finishes collapsing.
- Fix: pass the structure into `HurtGarrison` instead of looking it up afterwards. Add that test.
- Effort: under 1; do it together with P0.1

### P1: high-impact missing features and balance

**P1.1 Tell the player how to win** [read]
- Files: `Scripts/UI/GameOverlayModals.cs` (`QuickStartModal`), `Scripts/UI/FieldManualModal.cs`, `Scripts/Campaign/CampaignScreen.cs:351`
- Why it matters: the goal is 60 Victory Points (capital 10, major city 5, town 1), or four enemy capitals. The quick start says only "build your war economy". "VP 0/60" in the top bar has no explanation. The manual also omits the battle win rules, and gives wrong Aether numbers: +2.2 a second and +1.4 a man, against 1.1 and 0.9 in `Scripts/Magic/AetherPool.cs`.
- Fix: open the quick start with the goal; add a tooltip to the VP counter; mark the points on enemy cities; have the manual read its numbers from the constants.
- Effort: 1

**P1.2 A guided first battle** [tested: passive defence loses]
- Files: new `Scripts/Battle/BattleCoach.cs`, `Scripts/Battle/BattleScreen.cs`
- Why it matters: the natural beginner plan loses 76% as defender, and a mass charge loses 81% as attacker. Nobody explains that sectors, not kills, decide the battle.
- Fix: five short prompts that wait for the action: select, move, garrison, take or retake a sector, cast a spell. Skippable, first battle only.
- Effort: 2

**P1.3 Spell balance and AI casting** [tested]
- Files: `Scripts/Magic/SpellBook.cs`, `Scripts/Core/BattleHandoff.cs` (spell values), `Scripts/Battle/BattleSim.MortarsAndSpells.cs`, `Scripts/Battle/BattleAi.cs:520` (`CastBestSpell`)
- Why it matters: two spells decide battles, three do almost nothing, and the AI wastes Aether in a rotation.
- Fix: lower Arc Tempest and Viridian Barrage, strengthen Iron Hex Surge, Spectral Mist and Raise the Mud-Dead, aiming at +8 to +15 each. Give the AI a value per spell and a minimum worth casting.
- Effort: 2

**P1.4 Unit value outliers** [tested]
- Files: `Scripts/Core/UnitRoster.cs`, `Scripts/Campaign/Army.cs` (`CombinedStrength`, `ExtraGunShare`)
- Why it matters: the Golem costs 280 and 60 Aether, and drags its army down to 30.5%. Vickers teams are weak even in a trench, which is where players will put them.
- Fix: raise the Golem's staying power in defence and the Vickers' suppression when garrisoned; trim Templars; lower the rating of gun-heavy defenders; look at `central_aether` as a group.
- Effort: 2

**P1.5 The enemy attacks once a turn at most** [read]
- Files: `Scripts/Campaign/CampaignAIManager.cs:111`, `Scripts/Campaign/CampaignSim.cs` (`PendingClash`, `EndTurn`)
- Why it matters: after its first battle the AI stops moving all its other armies. A player with six armies faces an opponent who uses one. The AI also ignores taxes and reacts to only one threatened capital.
- Fix: a queue of battles, resolved one after another, with the AI's turn continuing after each. Saves need a new list with an empty default.
- Effort: 3

**P1.6 Capture does not clear the enemy's orders** [tested]
- Files: `Scripts/Campaign/CampaignSim.cs` (`FinalizeClash`)
- Why it matters: take Essen while it trains Sturmtruppen, and next turn they join the 1st French Army.
- Fix: clear both queues on capture and mention it in the turn report.
- Effort: under 1

**P1.7 Saving and loading refills once-a-turn limits** [tested]
- Files: `Scripts/Campaign/CampaignSim.cs:48-49`, `Scripts/Campaign/CampaignPersistence.cs`
- Why it matters: an army that has recruited can recruit again after a save and load.
- Fix: save the armies and regiments already served; missing values mean none, so v4 saves still load.
- Effort: under 1

**P1.8 Debt has no consequence** [read]
- Files: `Scripts/Campaign/EconomyManager.cs:200`
- Why it matters: the treasury is simply held at zero, so upkeep, including the +25% in hostile land, stops mattering when it should bite hardest.
- Fix: unpaid turns lower public order and stop reinforcement, with a warning the turn before.
- Effort: 1

**P1.9 Fatigue always favours the enemy's timing** [read]
- Files: `Scripts/Campaign/CampaignSim.cs` (`EndTurn`), `Scripts/Campaign/Army.cs:158`
- Why it matters: all armies rest before the AI moves. A player who forced a march is fresh when hit, while the AI's armies are still tired in the player's turn. Pushing too far has no price.
- Fix: rest each side at the start of its own turn.
- Effort: 1, plus a new check of AI-only campaigns

**P1.10 Music and event sounds** [read]
- Files: `Scripts/Audio/ProceduralAudioFactory.cs`, `Scripts/Audio/AudioManager.cs`, `Scripts/Audio/AudioSettings.cs`
- Why it matters: only rifles, machine guns, artillery, eight spells, two ambiences and one click exist. Winning, losing a sector and starting a turn all happen in silence.
- Fix: cues for victory, defeat, sector taken and lost, rout, whistle, melee, new turn and warning. Then two calm campaign themes and one battle layer. The trailer's score generator (`Tools/Trailer/score.js`) can make these without downloads.
- Effort: 3

### P2: polish, audio, onboarding and feel

**P2.1 Real settings** [read]
- Files: `Scripts/UI/GameOverlayModals.cs`, `Scripts/UI/MainMenu.cs`, `Scripts/Audio/AudioManager.cs:68-86`
- Why it matters: volume functions exist but no control calls them; there is only Mute, and it is forgotten on restart. No fullscreen, resolution or interface scale, and no settings in the main menu.
- Fix: one settings window for both places, stored in `user://settings.cfg`.
- Effort: 2

**P2.2 Text size** [seen, read]
- Files: `Scripts/UI/UiKit.cs`, `Scripts/UI/UnitBadgeOverlay.cs`, `Scripts/Battle/BattleUnitCard.cs`
- Why it matters: many labels are 11 to 13 pixels and badges 10 at 1600×900. On a laptop or television, state words such as "Pinned down" are hard to read.
- Fix: a minimum of 13, and an interface scale from 90% to 140%.
- Effort: 1

**P2.3 Battle readability when zoomed out** [seen, read]
- Files: `Scripts/UI/UnitBadgeOverlay.cs`, `Scripts/Battle/RegimentView.cs`
- Why it matters: the far badge shows only a stripe and health, not the unit type or that it is pinned. Uniforms, mud and trenches share one brown tone.
- Fix: a unit-type icon and a pinned or routing marker on the far badge; a faint side-coloured ground ring.
- Effort: 1

**P2.4 A result worth reading** [read]
- Files: `Scripts/Battle/BattleScreen.HudBuild.cs:332-345`, `Scripts/Campaign/CampaignEndModal.cs`
- Why it matters: a battle ends in one line of text and a button. There is no moment, and no lesson.
- Fix: winner banner, reason in one sentence, losses per regiment with portraits, city and Victory Points gained; a slow camera drift behind it.
- Effort: 2

**P2.5 Warn before enemy spells and sector losses** [read]
- Files: `Scripts/Magic/SpellVfx.cs`, `Scripts/Battle/BattleSim.MortarsAndSpells.cs`, `Scripts/Battle/BattleScreen.cs`
- Why it matters: artillery marks its target before landing. The strongest spells land at once, so there is nothing to react to.
- Fix: a 1.5 second rune on the ground for hostile area spells, and a clickable alert when a sector is being taken.
- Effort: 2

**P2.6 Battle controls** [read]
- Files: `Scripts/Battle/BattleScreen.Input.cs:16-70`
- Why it matters: Q and E rotate the campaign camera but fire mortars in battle. There are no keys for speed, stances or spells.
- Fix: plus and minus for speed, Z X C V for spells, Alt with Q or E to rotate; show the key on each button; later, rebinding.
- Effort: 1

**P2.7 Say what a battle costs** [read]
- Files: `Scripts/Campaign/CampaignSim.cs:423` (`CreateBattleSetup`), `Scripts/Campaign/BattleWindow.cs`
- Why it matters: "Take command" quietly spends up to 20 campaign Aether; auto-resolve spends none.
- Fix: show it on the button, with a switch to turn it off.
- Effort: under 1

**P2.8 Small regiments never starve** [read]
- Files: `Scripts/Campaign/Army.cs:158-171`
- Why it matters: 4% losses in hostile land round to nothing at 12 men or fewer, and regiments with a full size under 8 are exempt, so elite units campaign for free.
- Fix: carry the fraction to the next turn.
- Effort: under 1

**P2.9 Remove dead code** [read]
- Files: `Scripts/Battle/BattleAi.cs:45-300` (`UpdateDefenderAi`, `UpdateAttackerAi` and their helpers), `Scripts/App/GameStateNode.cs` (949 lines, mostly capture code)
- Why it matters: about 300 unused lines look like the live AI, which is in `AiSquadDirector.cs`. The next balance change could be made in the wrong place.
- Fix: delete the old AI; move the capture routines out of the autoload.
- Effort: 1

**P2.10 Keep long battles smooth** [read; not profiled]
- Files: `Scripts/Battle/AiSquadDirector.cs`, `Scripts/Battle/BattleAi.cs` (`SelectBestTarget`, `CastBestSpell`)
- Why it matters: the AI builds many temporary lists on each decision, some nested over all squads. That is a likely source of small stutters.
- Fix: profile first; then reuse buffers and spread decisions over several frames.
- Effort: 1

### P3: stretch goals and after Early Access

| Item | Files | Why it matters to the player | Fix | Effort |
|---|---|---|---|---|
| Events and war exhaustion | `Scripts/Campaign/CampaignSim.cs`, new `WarEvents.cs` | Turns 10 to 25 repeat the same decisions | Dated 1914-18 events with two choices; exhaustion lowers order | 3 |
| Army stances and withdrawal | `Scripts/Campaign/Army.cs`, `CampaignSim.cs` | The defender cannot refuse battle; beaten armies jump to the nearest city | Hold, screen or withdraw; retreat along roads | 2 |
| Sieges | `Scripts/Campaign/FortWorks.cs` | A fort is only a battle modifier | Surround to stop garrison recovery and supply | 3 |
| Sea control | `Scripts/Campaign/FreeRoamNav.cs`, `EconomyManager.cs` | Sea lanes are free; in one captured run Birmingham fell in January 1915 | A contested Channel; crossing costs a turn and coal | 3 |
| Diplomacy | new `Scripts/Campaign/Diplomacy.cs` | Two fixed blocs, no Italy or Ottomans to court | Neutrals with a leaning, swayed by successes | 3 |
| Reserves | `Scripts/Battle/BattleSim.Setup.cs`, `Scripts/Core/BattleHandoff.cs` | The system exists but is switched off | Bring a nearby friendly army in as a second wave | 2 |
| Doctrines | `Scripts/Campaign/EdictCatalog.cs` | Edicts are the only long-term choice, and the button cycles blindly | A list with effects, then a small tree | 2 |

---

## 4. Top 5 Next Implementation Phases

Ordered by impact for the effort.

| # | Phase | Contains | Sessions | Done when |
|---|---|---|---|---|
| 1 | **Safe saves and no traps** | P0.1, P0.2, P0.3, P0.6, P0.7, P1.6, P1.7 | 4 | A save made at any moment loads and can be played on; nothing is lost by one click; each bug has a test |
| 2 | **One set of battle rules, honest odds** | P0.4, P0.5 | 3 | Screen, tool and odds share one config; shown odds are within 5 points of measured results for forts 0 to 3 |
| 3 | **Teach the win condition** | P1.1, P1.2, P2.7 | 3 | A new player can state the goal after one minute and takes a sector in the first battle |
| 4 | **Spells and outlier units** | P1.3, P1.4 | 3 to 4 | Every spell is worth +8 to +15 points; every unit averages 40 to 60%; no army pair wins over 75% |
| 5 | **Sound and moments** | P1.10, P2.4, P2.1 | 5 to 6 | Every major event has a cue; victory and defeat have a screen; volumes are adjustable and remembered |

Phase 2 comes before phase 4 on purpose: tuning units against the wrong capture times would have to be done again.

After these five, the best next step is not more features but five to ten people playing the first hour unaided.
