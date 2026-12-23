# Getting-started video: script and shot list

Two minutes, 1080p, 30 fps: `Playtests/tutorial_getting_started.mp4`, with subtitles in the `.srt` beside it and as a track inside the file. `Playtests/` is not in git; rebuild with:

    python Tools/build_tutorial_video.py             # voice and edit
    python Tools/build_tutorial_video.py --film      # refilm the interface first
    python Tools/build_tutorial_video.py --no-voice  # edit only

The wording, clips and callouts the tool uses are in `Tools/Tutorial/chapters.json`. This page describes the cut of 2026-12-23; change the JSON first, then this page.

## Voiceover and shots

Clip times are seconds into the source file. **T** = `artifacts/trailer/raw/`, **N** = `artifacts/tutorial/raw/` (new pick-ups). Times in the video are when each line is spoken.

### 0:00-0:15 `01 // THE WAR FOR 1914 EUROPE`
| Time | Voice | Picture | Callout |
|---|---|---|---|
| 0:00.5 | Welcome to Over the Veil, where nineteen-fourteen warfare meets occult magic. | N `menu` 0.1: title screen | (chapter title) |
| 0:05.0 | Choose a side, command Europe turn by turn, and fight real-time trench battles. | T `entente` 2.5: charge; T `central` 8.6: golem | ENTENTE: France, Britain / CENTRAL POWERS: Germany, Austria-Hungary |
| 0:10.5 | Capture sixty victory points, or four enemy capitals, to win. | N `campaign` 7.8: zoom into the map | GOAL 60 Victory Points or 4 enemy capitals |

### 0:15-0:45 `02 // CAMPAIGN MAP & ECONOMY`
| Time | Voice | Picture | Callout |
|---|---|---|---|
| 0:15.5 | On the campaign map, pan across fifty settlements, from towns to fortified capitals. | N `campaign` 1.6: all of Europe | WASD Pan / MOUSE WHEEL Zoom / Q, E Rotate |
| 0:21.3 | Click your cities to build, and balance six resources, especially coal for munitions, and Aether for mythic units. | N `campaign` 12.8: Paris panel; N `review-campaign-ui` 12.8: queues | LEFT-CLICK a city: Build, Recruit, Taxes |
| 0:28.9 | Recruit regiments, then select an army to see how far it can march. | N `conquest` 3.3: recruiting; 6.8: reach and odds | LEFT-CLICK Select army / RIGHT-CLICK March or attack |
| 0:33.8 | Keep an eye on fatigue, and end your turn to rest and resupply. | N `review-campaign-ui` 18.3: news of each turn | ENTER End turn / TAB Next army |
| 0:38.2 | When armies clash, note whether you're attacking or defending. Then auto-resolve, or take command of the trench battle. | N `conquest` 10.1: battle window | ATTACKING or DEFENDING? Check your chance to win |

### 0:45-1:25 `03 // TRENCH BATTLE BASICS`
| Time | Voice | Picture | Callout |
|---|---|---|---|
| 0:46.0 | Every battle starts paused, so take a moment to read the field and queue opening orders. Press Space to begin. | N `review-battle-ui` 1.0: paused; N `conquest` 14.1: order lines | SPACE Play / Pause |
| 0:53.4 | Pan with W, A, S, D, zoom with the scroll wheel, and pause or double speed anytime. | N `conquest` 16.6: advance; N `playtest-review` 12.0 | WASD Pan / MOUSE WHEEL Zoom / 1x, 2x Speed |
| 1:00.4 | Left-click or box-select regiments, then right-click to move or garrison a trench. Drag to set facing. | N `review-battle-ui` 3.6: squads under orders | LEFT-CLICK, BOX Select / RIGHT-CLICK Move, garrison / DRAG Facing |
| 1:07.6 | Use trenches and craters for cover, and steer assaults through gaps in the barbed wire. Men caught in the open are soon pinned down. | T `central` 12.7: manned trench; T `entente` 24.3: landship over wire | TRENCHES and CRATERS give cover / WIRE slows you down |
| 1:16.1 | Before crossing No Man's Land, drop high-explosive artillery to pin defenders, or lay smoke to screen your advance and spoil their aim. | T `entente` 35.1: guns; T `destruction` 27.2: shells on wire; N `playtest-review` 7.6: smoke | Q Mortar / E Smoke mortar / Batteries: One spot, Creeping, Smoke |

### 1:25-1:48 `04 // ASSAULT MOMENTUM & AETHER`
| Time | Voice | Picture | Callout |
|---|---|---|---|
| 1:25.5 | Three front sectors shield the rear Command Trench. Attackers win by taking two, or the Command Trench. | N `conquest` 23.8: a sector flag falls | ATTACKER WINS 2 front sectors or the Command Trench |
| 1:31.9 | Losses drain Assault Momentum, against a fifteen-minute clock. Each captured sector restores fifteen percent. | N `conquest` 19.2 and `review-battle-ui` 19.0, closer on the momentum bar and clock | MOMENTUM falls with losses / CLOCK 15:00 / SECTOR +15% |
| 1:38.9 | Defenders win by holding the line. | T `destruction` 4.4: pillbox | DEFENDER WINS Hold until the assault breaks |
| 1:41.1 | Casualties charge your Aether. Unleash spells like Aegis Sigil, or Viridian Barrage, to break the stalemate. | N `conquest` 36.0: Aegis Sigil; T `central` 17.6: Viridian Barrage | SPELLS Click a spell, then LEFT-CLICK the target area |

### 1:48-2:00 `05 // FIELD MANUAL & SETTINGS`
| Time | Voice | Picture | Callout |
|---|---|---|---|
| 1:48.8 | Need a refresher mid-war? Click the question mark for the Field Manual, or hit Escape to save, mute, or change graphics. | N `review-campaign-ui` 24.9: manual; 26.9: game menu | ? Field Manual / ESC Save, Mute, Graphics |
| 1:56.4 | The trenches are waiting. Good luck, Commander. | T `entente` 5.5: following the charge | |

## Changes from the baseline text

| Baseline | Now | Why |
|---|---|---|
| Capture twenty-five cities to win | Sixty victory points, or four enemy capitals | The game's actual victory rule |
| Thirty-eight settlements | Fifty | The map has 50 |
| Click any province to balance your resources | Click your cities to build | Building is done in the city panel |
| View its movement ring | See how far it can march | Reach is now a painted area |
| Smoke shatters their morale | Smoke spoils their aim | Smoke cuts defenders' fire and does not touch morale |
| Fifteen-percent refund on their first breakthrough | Each captured sector restores fifteen percent | Paid once for every front sector |
| (not said) | Attackers win by taking two sectors, or the Command Trench | The rule new players need most |
| Escape for save, audio and graphics settings | Save, mute, or change graphics | There are no volume settings, only mute |
| Choose the Entente or the Central Powers | Choose a side | Shortened to fit 15 seconds; the callout names both |
| (not said) | Press Space to begin; men in the open are soon pinned | Chapter 3 had room |

## Footage: what was there and what was filmed

- **Reused:** the trailer's battle takes `entente`, `central` and `destruction` (1080p, 30 fps, no interface, so still current).
- **Not usable:** the trailer's `campaign` and `conquest` takes show the interface from before the 2026-12-22 redesign.
- **Filmed for this video, all with existing hooks:** `--trailer-shot=` `menu`, `campaign`, `review-campaign-ui`, `review-battle-ui`, `conquest`, and `--capture-playtest-review`.
- **Frames to avoid** (camera below ground): `conquest` 21.5-23.3; T `entente` 10-14.9 and 20-23.7.
- **Remaining gaps:** no take shows the mouse cursor, a selection box being dragged, or a right-drag for facing; the callouts carry those. The battle window, paused battle, city queues, manual and menu are short takes held on their last frame.

## Sound

The narrator is the local Piper voice used for the trailer, a little faster (length scale 0.95) and with less echo. `artifacts/tutorial/voice/ch01.wav` to `ch05.wav` hold one chapter each at its exact length. Game sound and the trailer's synthesized score duck under the voice; the mix is -15 LUFS.
