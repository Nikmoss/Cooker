# Cooking timing integration — 1 Jan 2027

Source branches: `fix/cooker-foundation` (fa9570a) and `testing-speeds` (1fb0728). This branch merges both, keeps the foundation fixes (quantity, real plate contact, sensible crust categories, cooling, liquid mass conservation and build/reset), and uses testing-speeds' independent face temperatures, slower core rates and liquid limits. It also retains the reduced chopping and shaker volumes. The mobile URP settings stay on the foundation version.

## Active basting prototype
- Preheat dry pan (H). Flip after golden crust forms on the first broad face.
- After both faces have developed a crust, add butter.
- Once at least 5g of butter has melted in a hot pan, hold **B** to baste. The top face receives butter heat and the boosted core rate. Releasing B stops that active boost. A small HUD message shows when basting is available or active.
- This is a keyboard prototype for basting, not a fully animated spoon mechanic yet. Mixed liquids are still intentionally rejected instead of losing ingredients.
- Food off the pan cools every face; visual colour now uses its own face temperature. Cut pieces inherit face temperatures and their new cut face starts at core temp.

## Measured C# simulation
The first test compiled the actual source files against a deterministic geometry/input/time harness (Tools/ThermalHarness). A separate real Unity validation followed, documented below. Idealised contact and preheated pan, no real player/input overhead. Timings are game seconds, not real-world food advice.

| Scenario | First face | Second face fully seared | Finish at core 58°C | Result |
|---|---:|---:|---:|---|
| testing-speeds before integration, passive butter | 66.2s | 131.2s | 163.2s | Core/crust pass |
| Combined, butter + hold B | 66.2s | 131.2s | 157.8s | Core 58.0°C, broad crusts 0.60/1.01, pass |
| Combined, butter without B | 66.2s | 131.2s | 173.7s | Pass, slower |
| Combined, dry-only (flips every 10s after sear) | 66.2s | 131.2s | 236.8s | Pass, much slower |
| Active butter from the beginning | — | — | core 75°C at 74.2s | Overdone, weak crust 0.13/0.00, fail |

After a 10s rest on the counter, the active-basted steak reaches about 59.3°C and its surface cools. Butter is the faster controlled finishing strategy, while attentive dry cooking is still possible rather than artificially impossible. Actual times include additionally moving ingredients, flipping and preheating. The newer player-facing action (B) is not a one-click automatic success: adding butter at the wrong time ruins the crust/temperature combination.

Cut fry of 0.025 × 0.025 × 0.10 units: directly frying in 180°C oil reached core 100°C and crust 0.50 in approximately 28.4s; boiling in water reached 88°C in 23.2s and then frying reached 0.50 crust in 31.7s. Both pass the existing potato requirements. Times will vary with cut thickness/stacking.

Regression checks passed at simulated 30/60/120 FPS: normal meal, B without butter, early butter, active vs passive finishing, cooling, boiling/frying, incompatible butter conservation. Compare the output at each frame rate using the harness.

## Unity smoke test
1. Open Kitchen and check Console for compile/import/runtime errors.
2. Preheat H; use Inspector FoodState (surfaceTemp, browning, core) in Play Mode, flip after first broad face reaches ~0.6. Sear other side to ~0.6. Note elapsed real time.
3. Put butter in pan. Once `butterAmount >= 5`, look for Hold B and hold B. Check core temperature rise, turn the steak periodically, stop at 58–68 and plate. Confirm a golden rather than burned result.
4. Reset with Backspace. Test early butter and B without butter: early basting should fail desired crust/doneness; B without butter should not accelerate.
5. Cut fries, test water and oil separately, and test plate quantity/stacking and off-pan cooling. For actual plating, season according to order (thermal harness does not assess seasoning).
6. Confirm Windows Build Profiles starts in Kitchen. Do not merge to main before successful real Unity validation.

The headless Unity runtime validation now passes the cases recorded below. A visual/manual mouse test and standalone Windows build remain to be tested.

## Real Unity Play Mode validation — 1 Jan 2027

Validated both source branch `testing-speeds` (1fb0728) and integrated merge `e73ada9` on Unity 6000.3.19f1, on a separate local checkout of the actual Kitchen scene. Used production Pan/FoodState/CookingRules and the actual GrabController.Rest physics placement; temporary runtime keyboard driver injected B before Pan.Update. The original user checkout and its uncommitted settings change were preserved.

| Actual Unity scenario | Measured result |
|---|---|
| testing-speeds, sear then passive butter | 163.10s, core 58.01°C, crust 0.990/0.603 — pass |
| Combined, dry sear faces then active B | 157.70s, core 58.07°C, crust 1.013/0.603 — pass |
| Combined, butter without B | 173.60s — pass |
| Combined, dry pan holding B | 236.70s, core 58.01°C, B inactive — pass |
| Combined, premature butter + B | 74.10s, core 75.04°C, crust 0.133/0 — fails order as intended |
| Direct fries | 28.30s, core 100°C, crust 0.502 — pass |
| Boil then fry | 23.00s to 88.03°C + 31.60s to crust 0.500 / core 100°C — pass |
| Incompatible butter in water | Original solid 100g preserved, pot butter 0g — pass |
| Plate support, 10s rest | OnPlate true, core 59.37°C, mean surface 54.31°C — pass |
| Backspace reset | Scene reloaded; fresh steak and pan — pass |

Unity imported and compiled both checkouts. **Zero captured runtime errors in the final integrated run.** A first synthetic keyboard test sent B at the wrong stage of the Editor loop, so the active-basting case was rerun with the actual runtime input driver; it then matched the numerical harness. The real Unity test used a 0.1s game timestep with scripted placements, not a visual/manual mouse playtest. Rendering/UI feel, physical keyboard/manual control and standalone Windows build remain unverified. No changes were made to main or either source branch.
