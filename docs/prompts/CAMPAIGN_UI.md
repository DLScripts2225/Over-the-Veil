# Campaign map: clearer screen and army markers

Status: steps 1 and 2 are done, and step 3 except the city badges (findings 1-12); the badges, 4 and 5 wait for the user's go-ahead. Written 2026-12-22 from the code and from `--trailer-shot=review-campaign-ui`,
which films every state of the screen (start, army, odds, army sizes, shelled city, capital, battle). Film it again after each step.
Do one step per conversation.

## What the review found
**Wrong information (bugs)**
1. Pointing at an enemy city without an army says "100% (Undefended)", but attacking it meets a garrison of 3-5 regiments
   (`CampaignScreen.UpdateHoverOddsCard`; `CampaignSim.BuildGarrisonArmy`).
2. When the player defends, the battle window shows the player's chance with the attacker's rating, such as "30% (Decisive)".
3. Edict texts promise about twice what the rules give: War Bonds +90 (really 45), Mobilization +60/+25 (35/15, and costs 30 T),
   Rationing +75 (30, and costs 25 T), Veil Sanction +15 (8). The Field Manual repeats these and has other old numbers.
4. Upgrade tooltips show the base price; the real one is 1.5 times it for level 2 and 2 times for level 3.
5. Recruit and build buttons stay lit when the player cannot pay; clicking then does nothing and says nothing.

**Hard to read**
6. Every army is the same three men, whether it has 1 regiment or 8. Size is only a number in brackets.
7. Army labels are the largest text on the map and spend it on movement points, even for enemies. They cover cities.
8. Sides are hard to tell apart: dark figures on dark bases, a near-white French banner, a faded German one.
9. British cities fly a flag that looks French. German flags have upright stripes and look French too.
10. Close up, the ground does not show who owns it; only the minimap does.
11. The movement border is loose yellow planks that cut through mountains. The enemy's red ring is cut by them as well.
12. Mountain shadows turn Dijon and Munich black.

**Missing**
13. After End Turn nothing shows what the enemy did; the bottom bar holds one line.
14. No list of armies, no "next idle army", no warning when ending a turn with unmoved armies, no keyboard shortcuts.
15. Panels use codes (T, M, C&S, sqd, MP). The city panel is a third empty while its header is one long line.
16. Unrest, queues, garrison strength and fort damage are invisible until a city is clicked.

## Steps
### 1. True information (small) - done
Fix 1-5. Take texts from the same constants as the rules: move edict yields into a table used by `EconomyManager`,
`ProvincePanelHud` and `FieldManualModal`. The odds card uses the real garrison. Unaffordable buttons grey out and say what is missing.
Tests: edict text matches income; odds for an empty enemy city equal the odds of the battle that follows.

### 2. Army markers that grow (the user's idea) - done
Size comes from regiments, strength from the rating the odds already use (`Army.StrengthIn`), so the marker never contradicts them.

| Regiments | Name | On the map |
|---|---|---|
| 1-2 | Detachment | 1 man, small base, 1 pip |
| 3-4 | Division | 3 men, 2 pips |
| 5-6 | Corps | 4 men and its heaviest weapon, wider base, 3 pips |
| 7-8 | Field army | 5 men, heaviest weapon, large standard, gold rim, 4 pips |

- The heaviest weapon is one the army really has: gun, mortar, tank or Golem, from the baked models. None: another man.
- Beside the flag a small plate shows side colour, pips, the strength number and a bar of men left. A worn-out field army
  keeps its size but shows a short bar, so size and health read separately.
- Label: name only, larger for the selected army. Movement shows only on the player's own armies, as a thin bar. Small icons
  for dug in, exhausted and low shells. Enemy armies show size and strength, not movement.
- Zoomed out, figures give way to the plate alone at a fixed screen size.
- Stronger side colours on base and banner, and a light on the figures so they are not black.
- New: `Campaign/ArmySize.cs` (pure, tested), `ArmyPlate.cs`, `ArmyHeavyPiece.cs`; change `ArmyMarker`, `MapLabels`, `CampaignMinimap` (dot size).

### 3. A map that shows who holds what (medium) - done except the city badges
Right flags (Union Jack, sideways German stripes); tint the ground faintly in the owner's colour at close zoom with a stronger
line at the front; softer mountain shadows; the movement area as one line laid on the ground with a light fill, the enemy ring
likewise; small city badges for fort level and damage, unrest, building and recruiting.

### 4. Panels (medium)
Army panel: regiment cards with portrait, name and men bar; strength and size; icons for movement and shells; recruiting behind
one button. City panel: header split into owner, order bar, garrison and fort; real icons for costs; use the empty third for
queues with turns left. Battle window: both armies side by side with portraits, one odds bar, terrain and fort as icons.
Words instead of codes. Split `CampaignScreen.cs` (763 lines) into HUD, army panel and battle window first.

### 5. Turn flow (medium)
A turn report after End Turn: battles, cities won and lost, forts damaged, units arrived, food short; clicking a line goes there.
A strip of the player's armies under the top bar. "3 armies can still move" on End Turn. Keys: Tab next army, Enter end turn,
Space centre on the selection, F1 manual.

## Limits
No rule changes, so no balance run. Keep 60 fps at 1080p with 12 armies on screen. Text at least 12 px at 1080p. Colours must
also differ in brightness or shape, for colour-blind players. No downloaded art.

## Order
1, 2, 3, 4, 5. Step 1 is first because the screen now gives wrong advice; 2 is what the user asked for and stands alone.
