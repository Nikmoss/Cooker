# Finite flour → beaten egg → breadcrumb prep

This feature adds reusable breading to ordinary raw steak, chicken, salmon,
potato, carrot and onion. It does not create a new recipe check box, replace
the thermal model or change an ingredient's base edible amount.

## Install into the Kitchen station

The station/bench installer supplies three **counter-top world points** (not
already raised centers). Each tray is a fixed physical .24 × .032 × .18m
root cube with a support collider and independent rim/fill art.

```cs
BreadingTray[] trays = BreadingSupply.Install(flourPoint, washPoint, crumbPoint);
```

Choose non-overlapping supported positions at least .25m apart horizontally
or .19m apart in depth. `BreadingSupply.Spawn(BreadingStage,Vector3)` also
creates a single tray. Integration owns the position of the shared prep
station; this feature never moves the current egg counter, camera or pans.

Flour starts with 150g, breadcrumbs 180g, and the wash **starts empty** with a
162g capacity. There is no restock inside a ticket; a normal scene reload
creates fresh station supplies.

## Player interaction

1. Crack actual intact eggs into the existing egg bowl with X, pick up the
   bowl and hold M until beaten. Move above the **EGG WASH** tray and press
   Space. The existing bowl first checks the wash destination, then the
   ordinary skillet pour. Only accepted actual edible egg mass leaves the
   bowl. White/yolk proportions and temperature are preserved. Discarded
   shell waste remains explicitly attributed to the bowl, never to food.
2. Pick up one raw ordinary piece, aim over **FLOUR**, then left-click
   again to actually release it. Once its downward face touches that tray's
   support, it receives only that face's coating (no SPACE). Pick it up,
   press F to flip, and release again for the opposite face. RMB free rotation allows
   other facing orientations. Repeat in **EGG WASH**, then **CRUMBS** if desired.
3. For double coating, do **flour → egg wash → flour → egg wash** on each
   face. A sufficiently complete first wash enables the second dry layer;
   second flour enables second wash. No extra grams from leaving food sitting
   in a tray, no extra coating without a new contact, no third layer. The
   tray HUD shows the downward face's F2/W2 progress after the first layer.
4. Skipping flour is possible but gives at most 35% egg-wash adhesion;
   retroactive dusting of that skipped layer is not permitted. Crumbs can
   adhere only to the actual outermost wet fraction. Plain batter is another
   wet binder: make 100g flour + 120g water in the general bowl, whisk M
   (or use stand mixer) until Batter, place on clear counter, then drop/flip
   food onto the bowl like a tray. Batter and egg are distinct constituents.
5. Pan-fry or deep-fry normally with H/K. The coating shows pale flour,
   glossy egg wash, coarse tan crumbs, then a golden/brown/charred crust
   driven by the **actual existing face browning** and historical surface
   temperature. The existing meat/vegetable heat, oil, mass, seasoning and
   scoring rules remain authoritative.
6. Prefer cutting before breading. If cut after coating, the existing
   exterior layers are divided by true face area; the fresh cut face has
   no breading. This preserves each constituent, not just total mass.

## Data

`BreadingModel` stores separate first and second flour/white/yolk layers, crumbs,
and batter flour/water grams on all six faces. Layer capacity is area-based
(85/145/170/190 g/m² for flour/wash/crumbs/batter respectively);
coverage is derived from actual received grams, never an arbitrary flag.
`BreadingCoating` is separate from `FoodState.amount`. For example, a 220g
chicken breast receives approximately 9.56g flour, 16.31g wash and 19.12g
crumbs when fully coated. Existing plate scores are unchanged. Detached
crumb physics, cross-contamination, coating moisture/thermal insulation and
coating-aware new scoring recipes are intentionally deferred.

The shader uses a continuous original-coordinate coating mask and existing
surface detail normal map. New cut faces receive no old coating; unbreaded
materials keep their prior appearance exactly.

## Model validation

```sh
dotnet run --project Tools/BreadingHarness/BreadingHarness.csproj
dotnet run --project Tools/EggHarness/EggHarness.csproj
dotnet run --project Tools/ThermalHarness/Harness.csproj
```

- 128/128 dedicated deterministic assertions: real beaten egg withdrawal,
  source shell ledger, full/empty wash, no fake mass, dry crumb rejection,
  skip-flour 35% adhesion cap, finite depletion, all six ingredient shapes at
  30/60/120 FPS, exact constituent conservation and unequal cuts along each
  of the three local axes.
- 68/68 existing egg checks and 360/360 existing cooking/visual-state/service
  checks passed. No heat/score logic or original scene edited.
- All changed C# parsed cleanly. Actual Unity integration still needs the
  supported prep-station installation, then GPU shader compile/render,
  real held bowl/SPACE transfer, dipping, cut/fry appearance and scene reset.

Shared ingredient station: the same flour mixing jar can refill the finite
flour tray via SPACE. A real whole beaten egg batch from the general
MixBowl can fill the wash tray via SPACE, just like the original egg bowl.
The wash receives only proportional white/yolk mass; shell waste is retained
on the source. These interactions deliberately share ingredients rather than
creating separate recipe-specific flour/egg supplies.

## Integrated validation
The prior integrated breading harness passed 134 checks, including six shared-ingredient
checks. Unity compiled and rendered the real workstation, finite flour/wash/crumbs,
cut inheritance and golden fried chicken. Actual generic beaten egg transferred
54g into the wash tray and retained 6g shell waste; a raw chicken breast received
9.5625g flour, 16.3125g wash and 19.125g crumb, then cut and fried to 83.53°C core
and 0.603 crust. Reset restored fresh trays and sources. Actual service regression
retained 100/0/100.

## Physical prep revision (Issue #2)

166/166 deterministic breading assertions and 46/46 mixing assertions passed
on the revised model. Added tests for opposite faces, alternating double
layers, no third layer, clean new cut faces and exact constituent conservation
for batter. Native contact/visual tests are separate from model assertions.
