# Fryer basket and fries

The enabled fryer now owns a removable, visible round steel-wire basket. Its
thin convex floor, rim segments, and handle are real pickup/support colliders;
the batched wire mesh has no colliders. The demo has no basket until its fryer
unlock; free cooking and the normal kitchen retain both the fryer and direct
single/group food placement.

* Drop cut potatoes into the docked basket using LMB (Shift+LMB still gathers).
* Turn on K as before. The same pan thermal/immersion rules cook the actual
  ingredients. No pre-cooked substitutes or special timing multiplier.
* Once settled, click the dark basket handle to lift the actual pieces.
* Hover the basket center above the plate and tap SPACE. The basket visibly
  tips and releases individual real pieces with gravity and angular dynamics
  into the plate's safe footprint. A blocked or inappropriate target retains
  the contents. A repeated press after emptying cannot create more food.
* Hover the basket above the fryer to lift/drain and click LMB at the original
  fryer center to lower. While lifted, the basket can travel over the plate
  for tipping, but it never parks on other cookware, counters, boards or
  plates. Invalid LMB attempts leave the actual basket and all cargo held
  (red marker); return to the fryer to re-dock. A loose obstruction in the
  fryer prevents lowering rather than intersecting the food. A loose
  piece outside the basket also prevents lifting until the player removes
  it, so there is no reachable single-hold trap. Ordinary single/group
  food loading and cooking still work in the docked basket.
* Slender potato batons now use rotational dynamics on normal physical
  releases. Broad slices and steaks preserve their chosen alignment, and the
  deterministic placement entry remains for prevalidated operations.

The new pure checks in FoodDropHarness cover long-axis classification and
safe landing radius; actual Unity cook, interaction, collisions and graphics
must be validated in the native test pass.
