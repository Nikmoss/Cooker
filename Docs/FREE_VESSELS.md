# Free cooking — real vessel contents (Issue #9)

This branch is based on the separately tested prep controls branch f49f778.
The goal is permissive simulation, not a catalog of special-case recipes:
a name like Batter, Dough or Hollandaise helps the player but is not a
permission to move, cook, combine or portion the contents.

## How to play

- **SPACE**, while holding a jar, bottle, small egg bowl, large mixing bowl
  or scoop above an open receiving vessel, meters the actual contents.
  You can stop mid-pour, combine whatever constituents fit, and transfer back
  and forth. Aim at the actual opening. Full, obstructed or out-of-range
  destinations reject without removing source grams.
- **G** while holding the new **Transfer scoop** (right prep bench) over a
  pan, tray, jar, bottle or bowl gathers actual contents (capacity 100g).
  Hold SPACE to pour them elsewhere. This permits moving contents between
  fixed burners without detaching cookware. Scoop from the real localized
  puddle or mixture; when no mixture is under the scoop, the native top fat
  or water phase is sampled. **P** puts a measured portion of any bowl/scoop
  contents onto a clear counter or plate, not only a named finished recipe.
- **X** cracks whole raw eggs into a vessel; Shift+X or Ctrl+X separates white
  or yolk with the other fraction retained in a nearby cup. Pour either cup
  directly into any pan and heat with H, J or K. Legacy whole sunny-side,
  poach and beaten-egg skillet paths remain for the corresponding physical
  situations; other cookware can use the general composition path.
- **M** whisks mixtures or stirs a localized pan patch to draw in adjacent
  native water/fat. **N** operates the seated large mixer bowl as before.
  The large and small bowls can receive any of the current compositional
  ingredients. Arbitrary mixtures, salt and pepper, raw and cooked material
  keep their real grams and temperature. Salt/pepper can be shaken into open
  vessel contents as well as solid food.
- Put a raw piece onto the contents of a bowl or tray, pick up and flip F,
  then drop the other face. The existing per-face flour/wash/crumbs/batter
  paths still apply when appropriate; arbitrary mixtures have independent
  component-bearing coatings, consumed only on fresh supported face contact.
  Food coated with an arbitrary mixture remains the original food. Cuts
  partition existing coating constituents by actual face area.
- Food pieces resting on bowls and the scoop can be carried as those same
  physical objects and poured into a receiver if their footprint fits.
  They keep their individual mass, seasoning and heat state instead of
  becoming invented liquid. Cooked structural pan patches can be picked
  up with LMB once set, or sampled with G; liquid patches use G.

## Simulation

`MixBatch` carries flour, sugar, milk, lemon juice, water, oil, butter,
white, yolk, rendered fat, crumbs, salt and pepper. Transfers preview an
exact proportional payload, accept against actual finite destination
capacity (including shared native/compositional pan depth), then debit
only accepted source mass. Temperature, mixing and cooked/browned progress
travel with the ingredients. Water loss is accounted for in the pan.
Unrecognized mixtures remain transferable and heatable. Native water/
oil/butter fields retain original splash, evaporation, fat rendering and
food-contact behavior. Cold butter composition heats before a gradual
transfer to the native liquid butter phase.

This is still a gameplay model, not an exhaustive physical chemistry
solver. Pan patches approximate localized contents and cooking state,
rather than free-form CFD; full, blocked, narrow or out-of-footprint
vessels impose real geometry/capacity constraints. Fixed pans and trays use
the scoop rather than relocating their burner/bench ownership. Solid
pieces aren't liquefied by the mixing tool. Plate placement uses actual
measured portions (P), not a full liquid simulation covering the plate.
Existing ticket scoring, ordinary solid cooking and campaign remain in
their prior branch; no new automatic recipe scoring is invented.

## Validation

Exact integrated source candidate `5531deb15b286e25c4972c0a8c2ec6df658b1946`
compiled in Unity. 2,716/2,716 new deterministic composition and transfer
checks across all 13×13 constituent pairs and four vessel capacities,
standalone fraction heating, non-recipe cooking, water loss and history;
788/788 previous deterministic gameplay checks, plus 14 native pan-scoop
model checks. Run `dotnet run --project Tools/VesselHarness/VesselHarness.csproj`
and `dotnet run --project Tools/ThermalHarness/Harness.csproj -- native-scoop`.

First actual integrated native Input System/PhysX matrix: **128/128**,
no runtime errors/warnings. Separate 18g yolk and 36g white heated in
localized pan regions to 102.99°C, cook progress .8818/.8802; raw patch
could not be picked up, cooked patch could. Actual scoop extracted hot yolk
at 101.73°C and retained heat/cooked state through another bowl. Separate
native fractions also went into different pans. Real milk/sugar/white/yolk
mixture transferred between small and large bowls, arbitrary salted
mixture coated one contacting face then the opposite on real F/redrop,
no idle conversion and exact cut conservation. Real flour draws native
pan water; native refill/mixed bottle, pre-scooped tray capacity and
blocked/full/outside rejection checks passed.

Independent actual cargo and cold-butter regression: 31/31. A genuinely
dry pan yielded zero when scooped. A real cut 20g butter piece was dropped
into the bowl and transferred cold to the skillet as 20g solid patch,
zero native butter. At actual low burner heat 46.78°C, melt began with
19.4g patch + .6g native, then conserved the full 20g in native butter.
Sixteen real cut fries retained 100g; a 6.25g fry was physically supported
in the scoop, moved with the scoop to the legacy bowl, picked up using
the exposed bowl rim and poured into the skillet as the same original
FoodState, restoring its collider and preserving its exact mass.

Independent direct crack, seasoning and general-bowl cargo test: 37/37,
zero runtime errors/warnings. Direct X/Shift+X/Ctrl+X into scoop/tray
accepted real fractions; salt and pepper rays transferred .160g each,
matching finite source depletion. Real LMB on the exposed bowl rim
captured the original supported potato, rejected a narrow jar as a solid
destination, then SPACE moved the same original food and seasoning into
the skillet.

A specifically unnamed composition (model Candidate and Result both
Unmixed) was prepared through real input: 36g white, 18g yolk, 40g milk,
20g sugar, 15g flour and .1536g pepper, total 129.1536g. Actual SPACE into
a medium hot skillet and M stir heated it to 102.615°C, cooked fraction
.85023, browning .01817, displayed Cooked mixture. Mass was conserved;
actual G scooped >80g and SPACE into a bowl retained the constituents
and cook history. These are native engine measurements, not real-food
safety/recipe advice.

Final native regressions on the same exact source: 90/90 existing prep and
unnamed cooked-mixture checks including meringue, dough, mayonnaise,
hollandaise, custard and beaten egg, 59/59 legacy whole-egg forms,
136/136 physical breading/batter/cursor and 27/27 full service. The earlier
custard portion diagnostic correctly rejected an occupied footprint;
retargeting a genuinely clear board through native P accepted the portion
and debited the source. Normal full service retained grades 100/0/100,
average 67 and clean reset. Combined final clean suites **508/508 actual
Unity checks** with zero runtime errors/warnings. Camera-only captures
verify separate yellow/white pan patches and real food coatings; the
polished appearance of these new mixture surfaces remains prototype art.
