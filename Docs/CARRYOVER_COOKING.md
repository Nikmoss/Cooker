# Carryover cooking and cooling

Based on user playtesting of the Milestone 3 art build. This commit changes the off-vessel thermal step only, not the existing active pan heat, liquid, browning or seasoning rates.

## Reproduction and correction

A shallow-oil sear followed by butter basting reached a 58°C core at about 122.3 game seconds. When the steak was moved onto the counter, the old model cooled all six faces toward ambient with the same 0.05/s rate and then rapidly pulled the core toward their arithmetic mean (0.025/s). It did show a small early carryover rise, but the center fell to 38.5°C after one minute. It also treated subsequently cooled cooked food as underdone during judging.

The corrected model separates an outer shell (25% of effective heat capacity) from the interior (75%). The six face temperatures exchange energy with the core, weighted by face area, before the shell loses heat to ambient air. Smaller and thinner pieces transfer and lose heat faster. The shell's heat loss during conduction equals the heat gained by the core; additional ambient losses and the existing moist-core boiling limit remain separate. Rates are calibrated to compressed game time, not a laboratory food-science model. The same thermal step applies off-pan whether held, on a board or on the plate.

Doneness and current temperature are now independent. `DonenessCore` and per-face thermal history retain the highest temperatures achieved. Cutting retains history but replaces the new face's crust with the cooked interior. A dish cannot become raw again just because it cools. The score uses achieved doneness, while feedback reports the actual mass-weighted serving core. Warmth itself is reported, not yet a separate scoring penalty. F1 debug includes current and max core.

Conceptual reference for the model: a [USDA Agricultural Research Service steak sensory-test protocol](https://www.ars.usda.gov/ARSUserFiles/30400510/protocols/SSFProtocolforsmallvolume.pdf#page=17) notes continued internal temperature rise after removal from heat. The game figures below are **simulation results, not real-food cooking or safety guidance**.

## Deterministic production-rule harness

| Time after removing shallow-oil steak | Old core °C | New core °C |
| --- | ---: | ---: |
| 0 s | 58.0 | 58.0 |
| 5 s | 59.6 | 59.4 |
| 10 s | 59.6 | 60.5 |
| 20 s | 56.9 | 62.0 |
| 30 s | 52.4 | 62.7 |
| 45 s | 45.1 | 63.0 |
| 60 s | 38.5 | 62.6 |
| 120 s | 24.6 | 59.3 |

- Pulling the steak at 55°C after a proper sear and active baste finishes the rest at about 59.9°C, inside the game's existing medium-rare target. Pulling at 66°C peaks at 70.6°C, outside it. Thus timing the rest is a skill, not an automatic success.
- A coarse 25g potato cut removed at core 88°C peaks around 98.7°C and then gradually cools, rather than abruptly becoming underdone. Thin pieces lose heat faster than a thick steak; moist centers do not exceed the 100°C in-game limit.
- Deterministic harness: 201 checks passed across 30/60/120 fps, including 39 new rest checks. The new checks include energy conservation with ambient losses turned off, no spontaneous warming at ambient, peak doneness preservation and correct inherited cut history.
- Run `dotnet run --project Tools/ThermalHarness/Harness.csproj`; pass `-- rest-trace` for the focused 60fps trace.

## Unity validation

- Unity 6000.3.19f1, isolated Windows Play Mode: **15/15 focused carryover checks and 26/26 full service regression checks passed**, zero runtime errors and clean compiler/exception scan.
- Actual shallow-oil sear and active butter baste unchanged, removed at 122.0s, core 58.00°C. Actual rest: 10s 60.53°C; 30s 62.70°C; 40s 62.95°C; 60s 62.60°C; 120s 59.28°C; 240s 52.17°C. Peak 62.96°C at 42.2s. Cooled steak was still judged correctly cooked and reported serving core 52°C; cooled crust color was unchanged.
- Recontact heated the cooled steak from 52.17 to 62.96°C, then it peaked at 66.38°C when removed again. Actual Cutter pieces preserved that peak and exposed cooked interior color.
- Four actual cut fries: 49.4s cook to 88.03°C core, 0.68 crust; rest peaked at 98.75°C at 29.7s, never exceeded 100°C, and cooled to 95.32°C at 60s, 84.08°C at 120s. Subsequent cuts preserved peak history and regenerated art.
- Full first/second/third ticket scores 100/0/100, average 67, with active steak and fries thermal times unchanged. Enter, F1, Backspace and fresh stations worked.
- Player build and human playtest still pending; this iteration is ready for Nick's manual feedback.
