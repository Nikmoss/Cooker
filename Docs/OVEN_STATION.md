# Physical oven (Free Cooking)

A compact stainless countertop oven is installed on its own actual extension
to the right of the produce counter. The original, prep, and produce worktops
remain reachable. The oven is not spawned, rendered, or collidable in any
current three-stage demo, Campaign, or Taste Challenge.

## Controls

* The oven starts off, with the door open and the tray extended to the front.
  Ordinary LMB food pickup/drop works on the real exposed tray. P from a held
  mixing bowl portions real prepared dough, batter, foam, or custard on the
  tray. SPACE pours liquid/mixture into it, G scoops its actual contents;
  seasoning reaches real food/mixture.
* O toggles power. SHIFT+O cycles 100, 140, 180 and 220°C (default 180).
  The setpoint is not the measured oven temperature: preheat if useful.
* L or the door handle/release button moves the tray and door. Opening first
  hinges the door down, then extends the rails/tray; closing retracts before
  shutting. Put down held tools before moving; let falling food settle.
  A blocked sweep, overhanging food, or oversized stack is rejected visibly.
  The original FoodStates travel with the real tray; no ghost colliders or
  replacement/conjured portions. Only actual settled supported pieces heat.
* The thermometer reads actual food core/contact face, tray metal, local tray
  contents or the modeled outer casing. The appliance panel gives separate
  measured chamber air, rack temperature and commanded setpoint. Opening
  loses chamber heat; the extended metal rack retains/cools and exchanges
  actual heat with its supported food.

## Actual cooking

Dry-air heat reaches all exposed faces; a bottom face touching real metal
also receives conductive heat. This uses the shared ingredient composition
and physical profiles, actual six-face/core state, water/evaporation ledger,
softening, browning and burn; normal pan rules remain unchanged. Actual food
and tray Batch exchange signed sensible energy with the appliance reservoirs.
A melted/rendered/exuded constituent enters the real finite tray only for
accepted grams; rejection keeps the actual source mass.

A dough, aerated foam, or egg/milk mixture uses its real existing composition
and work, not a selected recipe. A structural mixture actually sets and loses
moisture; its baked state and serving identity are retained. The HUD shows
actual core and setting progress. Low/medium/high oven settings create
different time/crust/burn windows. Open and inspect when appropriate. Baked
set contents placed directly in the tray can be clicked to lift a genuine
portion; remaining fluid contents are scoopable. Unrelated existing
non-oven-modeled utensils are not silently baked or deleted; portion/pour
their real contents onto the tray first.

The independent Tools/OvenThermalHarness validates the appliance thermal
and door/rack policy, not the Unity colliders/input or food cooking itself.
Native combined validation must cover actual opening/closing/loading,
obstructions, genuine roast and baking, temperature probe, transfers and
legacy scenes before the branch is owner-ready.
