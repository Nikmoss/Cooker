# Milestone 1 — simulation and seasoning

This stage completes the next core simulation mechanics and stops for Nick's manual playtest before starting the customer/order loop. Current branch: integration/cooker-testing-speeds. No new campaign, game loop or art vertical slice yet.

## Controls

- H / J / K retain the original on/off shortcuts for skillet, pot and fryer.
- **Shift + H / J / K** cycles the selected vessel from High → Medium → Low → High and enables it. The HUD shows actual temperature and selected heat.
- On the front-right of the counter, new prototype **Oil** and **Water** bottles are grabbable like other tools. Pick up, move above a vessel, hold **Space** to pour. A visible stream and remaining quantity feedback are shown. A full vessel only accepts the capacity available, and pouring away from a vessel does not silently consume the supply.
- Butter still melts as a solid. Shallow melted butter/oil allows **B** basting once enough butter is present. The deep fryer is not treated as a basting pan.
- Salt and pepper: same held + **Space** controls, sweep over one item or a batch, flip if needed, release to stop.
- Backspace resets the Kitchen, including the authored liquid state and prototype bottles.

## Simulation

Three conserved amounts per vessel (oil, butter, water) and derived depth. An existing initial oil/water depth converts once to its initial mass. Oil/melted butter share a fat phase; water stays as a distinct lower phase. Water contact keeps the actual touched food face wet and its liquid temperature limited, while fat contact can brown it. Depth and maximum capacity are Inspector-tunable. This is a simplified game model and not a real-world cooking/chemistry tutorial.

Adding room-temperature liquid cools the vessel based on existing contents and a configurable thermal mass. Heat has Low/Medium/High targets, with thermal inertia after switching off. Water evaporation is tracked explicitly (rather than silently lost): the amount disappearing is accounted as evaporatedWater, while oil and butter remain. Hot mixed water/fat produces a brief localized in-game splash/steam response, and hot oil/butter gives a smaller foam response. Existing bubble material and bounded particles are reused; the reaction also drives the sizzle sound. No change to real-world cooking safety is implied.

Pure steak/potato tuning is preserved. Shallow oil transfers heat to the core according to the submerged face fraction, so it leaves room to add butter after searing instead of treating a thin oil film as deep frying. An additional shallow-oil steak route reaches both golden faces in ~103s with core ~45°C, then reaches 58°C with butter and B in ~122s. Earlier reports of incompatible butter being rejected are historical, superseded by this liquid system.

## Seasoning

Shaker uses immediate fixed pulses (24 sampled rays), an adjustable cone and bounded per-face area compensation rather than single-hit inverse-volume doses. One broad steak face and a cluster of small fries are both practical to season. Existing salt/pepper strength and order thresholds are retained. The visual spray has small airborne grains and settled grains that remain attached to food, with bounded particle budgets instead of spawning a GameObject/material per grain. Audio responds to holding/release; local randomness avoids changing unrelated gameplay.

Actual isolated Unity seasoning tests (17/17 passed, zero runtime errors):
- Steak salt 2.92/2.92 and pepper 2.115/2.112 on its two faces, within existing order.
- Four actual cut potato pieces: weighted salt 1.104 and pepper 1.161 after 1.8 s, all pieces hit.
- Sixteen actual cut pieces: salt .904, pepper .887 after 3.2 s, all pieces hit.
- Held without Space and unheld with Space do not dose; release stops audio/new grains, deposited grains remain. Intentional prolonged seasoning can still over-season. Settled grains bounded to 640 per shaker, peak flight 37 in test, only two visual particle systems per shaker.

## Game-rule regression (C# numerical harness)

137 checks passed across simulated 30/60/120 FPS, using actual source compiled with test-only engine stubs. The previous sear/baste timing (157.8s), fry readiness (49.5s coarse center, 30.6s golden thin fry), and rest cooling remain stable.

- Dry heat reaches Low 110 / Medium 155 / High 200 game-degrees, and Off cools gradually.
- Solid butter melts into fryer oil, conserving the original 1800g oil and 100g butter; 0.18 → 0.19 depth. Deep fat cannot trigger shallow basting.
- 100g oil + 50g butter gives a mixed shallow fat layer and valid basting.
- Cold mixture does not splash; the lower immersed face contacts water while the upper immersed face contacts fat.
- Hot mixture responds, cools and tracks all water evaporation, leaving oil mass unchanged.
- Pan capacity accepts partial quantity and rejects excess rather than destroying it.
- Recheck actual integration via Unity after combining seasoning and liquids.

## Manual playtest checklist (stop after this milestone)

1. Fetch/Pull the integration branch, open Kitchen, enter Play Mode. Check Console.
2. H/J/K on/off; Shift+ each to change heat. See distinct targets and residual heat after off. Let a dry pan reach high heat, lower it, observe response.
3. Pick up each bottle and hold Space away from a vessel (quantity unchanged), then above a vessel (quantity decreases, layer grows and stream appears), release/dropping stops.
4. Add butter into oil, observe separate amounts and fat depth, calm foam; test shallow B basting and no B in the deep fryer.
5. In-game liquid reaction: mix water/fat when hot vs cold, see localized bubbles and temperature drop only as appropriate. Watch water quantity decrease due to evaporation. Oil remains.
6. Cut potatoes into four and sixteen pieces, shake salt/pepper over them. Compare single steak and clusters; rotate/flip to reach intended faces, and use deliberate excess as a negative control.
7. Cook regular steak/fries without mixing, check previous timings, serving feedback and Backspace reset.
8. Send feedback/screenshots or Console errors. We will not start Milestone 2 until Nick approves.
