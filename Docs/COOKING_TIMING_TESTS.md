# Cooking timing integration — 1 Jan 2027

Source branches: `fix/cooker-foundation` (fa9570a) and `testing-speeds` (1fb0728). This branch merges both, keeps the foundation fixes (quantity, real plate contact, sensible crust categories, cooling, liquid mass conservation and build/reset), and uses testing-speeds' independent face temperatures, slower core rates and liquid limits. It also retains the reduced chopping and shaker volumes. The mobile URP settings stay on the foundation version.

## Active basting prototype
- Preheat dry pan (H). Flip after golden crust forms on the first broad face.
- After both faces have developed a crust, add butter.
- Once at least 5g of butter has melted in a hot pan, hold **B** to baste. The top face receives butter heat and the boosted core rate. Releasing B stops that active boost. A small HUD message shows when basting is available or active.
- This is a keyboard prototype for basting, not a fully animated spoon mechanic yet. Mixed liquids are still intentionally rejected instead of losing ingredients.
- Food off the pan cools every face; visual colour now uses its own face temperature. Cut pieces inherit face temperatures and their new cut face starts at core temp.

## Measured C# simulation
The actual source files were compiled against a deterministic geometry/input/time harness (Tools/ThermalHarness), not the Unity Editor. Idealised contact and preheated pan, no real player/input overhead. Timings are game seconds, not real-world food advice.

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

A separately connected Unity-equipped desktop may be needed for Play Mode. Compilation in the harness is not evidence that project import, real physics/rendering, or Windows build pass.
