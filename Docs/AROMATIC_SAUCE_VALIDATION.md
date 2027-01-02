# Aromatic pan sauces: native verification

Tested runtime commit: `0efd36b806f5aee7f3c89ce5e3cc02ccf0b5ac9b` (tree `d9925e7ce9865b1b026eed7aa01a503513aba818`).

Unity 6000.3.19f1, isolated project and native mouse/keyboard actions. Final exact run: **544/544 assertions**, no runtime errors or warnings. The focused run was 161/161, three-stage Demo 252/252 (scores 100/100/100; stock and fond absent outside Free Cooking), Taste Challenge 104/104 (100/100), legacy Campaign/service 27/27 (100/0/100).

## Cooking observations

- Dry garlic initially transfers no flavor without actual carrier. A real self-exuded trace water layer can carry a capped aromatic load; no phantom fat is generated.
- Butter at 110°C: first garlic/parsley aroma at 6.5/4.9 simulated seconds; no burn after 35s. At 180°C: first aroma at 2.3/2.1s, garlic begins burning around 22.4s. Real late basting transfers aroma to the opposite steak face, conserving source load.
- Native stock pour accepted 100.8g (92.736g water, 8.064g solids). Local stirring dissolved actual steak fond; extracted/deposited flavor and remaining fond balance.
- After about 192.7 simulated seconds, stock reduced to 41.968g, viscosity .566, scorch 0. A further 60.1s of high heat left 5.444g, scorch 1.300. Solids and flavor follow accepted transfers and actual evaporation.
- A real 20g spoon scoop, return and plate transfer preserved proportional source/fond units. Full receiver rejects with neither source debit nor ghost stream.
- Plain water also dissolves actual fond. Its separate temperature and local handheld probe follow the vessel's real water layer; drying reaches zero water/depth, with residual rendered fat still conserved. A locally dry point reads actual cookware at 200°C.
- Final native screenshots show smoother reduced sauce (radial metallic glare removed), less glossy darkened scorch, warm real fond-water tint and retained visible plating. Existing broad rendered-fat film can still partially obscure subtle fond.

## Performance

Matched native 1080p D3D11 test on the same GTX 1650 system, 4s warmup and 16s sample: median 214.05 FPS idle, 197.08 active, 1% lows 134.73/81.37; GPU median 4.524/4.773ms. Prior phase1 198.84/184.15; prior stable 209.51/185.32. Separate actual steak/stock workload 205.39 FPS median, 115.87 1% low, GPU 4.762ms. No observed performance regression within these runs; variability may reflect system load.

## Deterministic checks

SauceLedger 237/237 on final visual follow-up; thermal regression successful. Combined predecessor also passed Vessel 3621, Mixing 66, TasteLedger 6055, Taste 1505, TasteOrder 138, BowlSurface 5966, Breading 166, Egg 68, PanSeasoningVisual 36, SeasoningFlow 57, DemoProgression 15398, CampaignIntegration 40 and authored assets 91/91; all passed. Native exact final validation above is authoritative for runtime behavior. No production build is issued at this intermediate milestone.
