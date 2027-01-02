# Compositional pan contents and native scoops

The pan is not a recipe selector. Pure water, oil, butter and rendered fat
use the original native water/fat fields, heat, capacity and splash path.
A non-native ingredient or arbitrary batch enters a localized compositional
patch at the validated pour location; separate patches can coexist until
their wet edges contact. They heat, set, brown and lose free water through
the shared `MixBatch` cooking model. This includes white-only or yolk-only
egg fractions without requiring a whole egg or beaten recipe. Cookable
patches can be scooped and transferred with the general utensil. Whole egg
cracking remains its existing independent form-cooking path.

- Native liquids and compositional patches reserve one shared vessel
  capacity. Actual accepted grams only; full pans cannot hide extra material
  in a secondary ledger. A patch stores the exact temperature, constituents,
  shell attribution and existing mix/cook history in `MixBatch`.
- Scoop over a patch to withdraw a proportional aliquot; otherwise the native
  top phase (fat above water) is scooped. A dry location cannot access a
  distant puddle. The liquid height field is actually debited near the scoop
  point, and the original mass fields/visuals are refreshed.
- In a water-filled pan, dry flour, crumbs or sugar absorb nearby water into
  their patch. Hover over the pan with empty hands and hold **M** to stir the
  nearby patch and incorporate actual adjacent water/fat. In a fryer, oil
  remains available for frying unless intentionally stirred in. This is a
  bounded compositional approximation, not CFD or full 3D fluid/solid mixing.
- Patch color is determined from actual ingredients (white vs yolk etc.),
  cooked fraction and browning. Local shape spreads with mass, clips to the
  vessel and uses real local native liquid surface height; presentation has no
  added colliders and cannot create/debit ingredients. Solid food still uses
  its established thermal/scoring model.

## Validation

The original thermal harness can additionally exercise native extraction
without loading Unity art:

`dotnet run --project Tools/ThermalHarness/Harness.csproj -- native-scoop`

14 assertions check finite local withdrawal, dry/blocked location rejection,
exact native mass and phase composition, preview vs commit, source/destination
conservation, temperature and shared native/mixture capacity.
Native Unity compilation, rendering and actual user-input transfer tests are
the integration validation owner’s responsibility.
