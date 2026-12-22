# Brief: army ratings ignore regiment count

Status: not started (written 2026-12-21, after commit `d60acce`).

## Problem
`Army.CombinedStrength` adds up regiment ratings. At equal rating, the side with more regiments wins far more often, so the odds card, auto-resolve and campaign AI misjudge those fights.

Evidence (no guns, equal rating, varied maps, seed 91, 40 battles attacking and 40 defending):

| Regiments | Smaller side | Wins |
|---|---|---|
| 3 v 4 | Entente / Central | 18% / 23% |
| 5 v 6 | Entente / Central | 16% / 9% |
| 3 v 3 | Entente / Central | 48% / 53% |
| 5 v 5 | Entente / Central | 64% / 36% |

The cause is not known. The probe matches ratings by removing men from the stronger army, so the side with more regiments fields them understrength. Damaged regiments may therefore be underrated, rather than regiment count itself mattering. Separate these two first: compare full regiments with damaged ones at an equal regiment count.

## Steps
1. Find the cause with the battle probe.
2. Fix it in `Army.CombinedStrength` or `Regiment.StrengthIn` (`Scripts/Campaign/Army.cs`), so every caller agrees.
3. Recheck guns afterwards: small two-gun armies in 1918 win 21-28% at `ExtraGunShare` 0.5; 0.25 gave 28% (Central) and 50% (Entente). The user chose 0.5, so ask before changing it.
4. Run the full tests and the campaign probe. Compare with Entente 52 / Central 68, median end turn 25, 49 runs reaching 1918. Watch for further drift towards Central (it was 60/60 before the gun rating changes).

## Probes
`docs/prompts/rating-probes/` holds the sources as `.txt`, so the game project does not compile them. Copy each `.cs.txt` to its own scratch folder as `Program.cs`, with `probe.csproj.txt` as the `.csproj`, then run `dotnet run -c Release`. The project file points at `C:\Over the Veil`; change that path on another PC.
- `battle_probe`: arguments `E|C S|L year runs cases...`. First is the side under test, then small (3 infantry) or large (5). Cases `0 1 2` are its gun count against an enemy with one extra regiment; `0m 1m 2m` are against an equal infantry count. Example: `E S 1914 40 0 0m`.
- `campaign_probe`: no arguments, 120 AI-only campaigns.
