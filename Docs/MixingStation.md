# Compositional mixing station (prototype)

The general steel bowl is separate from the small egg-only bowl. Add actual ingredients,
not a recipe selection. HUD reports grams, temperature and inferred mixture state. All
targets start empty and source quantities decrease; the same bowl can be used by hand
or put on the stand mixer base. Empty space beside the bowl is necessary when separating eggs.

## Inputs and actions
- Hold a whole egg directly above the general bowl: X cracks both fractions; Shift+X
  adds white and deposits a separate yolk cup nearby; Ctrl+X adds yolk and retains
  a separate white cup. No clear supported space for the retained fraction means
  separation is rejected without consuming the intact egg. Shell waste is tracked.
- Flour, sugar, milk, lemon juice and retained egg cups: hold SPACE above the general
  bowl; stop when the displayed grams are right. The same flour jar also refills the
  flour breading tray only up to the accepted capacity. The original water and oil bottles
  use their curved stream into the same actual bowl (oil flow is metered).
- Cut the existing actual butter into a desired piece, hold above the bowl, press
  SPACE. It transfers the entire valid piece, mass and temperature, not arbitrary butter.
- Hold M while holding the bowl or aiming at the placed bowl to whisk/knead.
  Set bowl squarely on the stand mixer base and aim at bowl, press N to toggle.
  The beater rotates and continues mixing while another ingredient is held. Lift
  bowl off dock to stop. Use the mixer for slow oil addition.
- For a bain-marie, hover the bowl close over deep, clean water in a heated pot.
  Actual local water depth and temperature determine heat transfer. Hold M to whisk
  while heating. Remove to cool; excessive heat can permanently split/curdle.
- Finished sauces/meringue/dough: hold bowl above a clear supported board or plate
  and press P to portion (40g normally, 70g dough; small remainder comes out together).
  The source loses the portion's exact mass. Portions are actual grabbable FoodState
  objects with derived composition and temperature and existing seasoning/thermal
  handling. Plain beaten egg uses SPACE over an open shallow skillet instead,
  transferring a real EggState with the existing omelette / scramble simulation.
  A beaten whole-egg batch can also pour into the actual egg-wash breading tray.
  Edible white/yolk grams are conserved and shell waste stays in the source ledger.

## Example targets (compressed gameplay, not culinary advice)
- Meringue: 36g white + 45g sugar. Whisk until stiff/finished. Yolk or oil contamination
  prevents the airy result; creaminess grows in the bowl model.
- Dough: 100g flour + 62g water, knead. Milk can hydrate flour; a wet or dry ratio
  does not count as developed dough.
- Batter: 100g flour + 120g water (acceptable water/flour ratio .95–2.1).
  Whisk M or use the mixer until the bowl says Batter. Place the bowl on an
  open counter; release raw food over the bowl, pick up and F flip/release again
  to coat each actual side. Only accepted batter flour and water are withdrawn.
  Unlike dough or sauces, batter is not portioned with P.
- Mayo: either 18g separated yolk + 6g lemon, or a whole cracked egg
  (36g white + 18g yolk) + about 6g lemon. Season to taste; for either,
  dock, N, or use M, then incorporate about 60g oil while whisking.
  The whole egg's retained white gives a lighter cold mayonnaise and a
  water-adjusted oil range; yolk remains the emulsifier. Too much loose fat
  without incorporation can still split the mixture. Whole egg does not
  turn the butter-based warm hollandaise into mayonnaise.
- Hollandaise: 18g yolk + 6g lemon + 40g butter in small pieces. Whisk over warm
  water bath, around 60–69°C in the bowl, until emulsion and thickening develop.
  Remove from heat before excessive temperature.
- Custard: 18g yolk + 120g milk + 20g sugar. Whisk at a gentle water bath until
  thickened in the 70–84°C range, pull before overheating. Cold whisking won't set it.
- Whole egg: 36g white + 18g yolk; M until beaten, SPACE over skillet.

## Scope
This is a finite-ingredient mixer and hand whisk, not a full computational liquid
simulation. It does not yet include a separate blade blender/purée model, baking/
oven, returning plated portions into other vessels, surface coating from other
finished sauces, or new recipe scoring requirements. Plain batter supports physical coating. Raw dough and raw meringue
remain non-edible for present orders. Recipe candidates are approximate gameplay
thresholds; visual portions are simple procedural food meshes, not finished art.

## Deterministic check
`dotnet run --project Tools/MixingHarness/MixingHarness.csproj`
Tests component mass / capacity / invalid inputs / retained shell waste / actual
portion extraction / all five mixture outputs / plain beaten egg / contamination,
ratio and heat failures / 30, 60 and 120 fps.

## Integrated validation
The full advanced-mixing candidate passed 698 deterministic checks across thermal,
egg, liquid trajectory, customer layout, seasoning, breading, and mixture systems.
An isolated Unity 6000.3.19f1 checkout compiled and ran 87/87 native runtime checks
with zero warnings/errors; the 27/27 full campaign service regression retained
100/0/100 scores and reset the real mixer, jars and trays. The warm-water recipe
fixtures used actual pot/bowl coupling but a controlled water temperature.
Meringue took 16.7s of actual whisking, dough 12.1s, hollandaise 10.9s at 66.99°C
and custard 21.5s at 79.88°C once staged over the bath; mayo reached full emulsion
while oil was metered into the running mixer. These are gameplay seconds.

An additional 41/41 native Unity checks included the original EggBowl supplying
real wash, salmon/carrot/chicken coating conservation, fried chicken on a plate,
and a general beaten-egg portion cooked in the skillet. The test also manually
regulated the real J burner (no temperature overrides): hollandaise 13.8s at
67.43°C and custard 20.9s at 80.42°C, for 155 actual checks total. That bath
requires fairly frequent toggles at compressed game speed; lifting the bowl
in and out of the water is a useful control alternative.
