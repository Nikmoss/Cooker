# Experimental solid-food drop and stacking

Based on the fully Unity-validated `feature/feel-polish` branch. This is a
separate experimental presentation/interaction change, not a change to the food
chemistry or cooking model.

- Native LMB release of ordinary solid food onto a valid counter, cutting board,
  plate or another food starts a short genuine Unity Rigidbody drop. Original
  collider, mass in grams converted to kg, normal gravity, continuous collision
  detection, bounded solver damping and real support/contact determine where the
  food comes to rest. No new ingredient or mass is created.
- The existing preview validates the landing and multi-piece formation first.
  Group releases keep spacing and use real collision; removing the lower food
  wakes directly supported ingredients so they can descend onto the remaining
  supporting surface. No collision simulation occurs while a player holds food.
- To keep slicing and side-specific heat reliable, rotation remains constrained
  to the player's chosen orientation. A stable supported body settles back into
  ordinary deterministic food ownership; tiny vertical contact gaps are removed.
  A three-second recovery guard restores a valid supported position rather than
  losing food. Cutting pauses while the target moves. Serving waits for settlement.
- Programmatic placement, specialty egg forms, liquids, cookware and direct
  placement into the pans retain the exact approved existing interaction.
  Full tumbling, fracture, deformable solids and pan/utensil physics are not
  part of this first pass. Do not merge this branch into main before playtesting.

## Validation in cloud

`dotnet run --project Tools/FoodDropHarness/FoodDropHarness.csproj`: 29/29
checks cover height/mass limits, contact-connected stacks, resting thresholds,
fallback guards and fixed-step settling. Roslyn parsed all changed C# with zero
syntax errors. Real Unity Rigidbody collision and visual behavior were **not**
run because the Windows computer was shut down at the end of preceding work,
and cloud has no installed Unity Editor.

## Native playtest checklist (Unity)
Open MainMenu, Free Cooking or a direct Kitchen scene, and use real LMB drops:
1. Drop a potato piece from the normal/raised grab height over a board. It should
   descend and settle, remain grabbable, and not gain or lose mass.
2. Place 2–3 fries or steak slices on one another, then pick up only the bottom
   piece. Unsupported pieces should descend onto the lower valid surface.
3. Shift+LMB gather three adjacent cut pieces, then drop on a board and plate.
   Confirm no intersections/explosions, accurate count and unchanged mass.
4. Attempt a cut while the piece moves; wait for settlement, then cut normally.
   Confirm original direction, split, coating and doneness rules remain intact.
5. Pan placements, egg cracking and bowl/dock actions should behave as before.
6. Serve a dish while a piece is mid-flight: it should wait; retry after settling.
   Test the normal steak/fries order, Backspace reset and Free Cooking.
7. Verify no Rigidbody/physics warnings or leaked components after repeated drops.

All 698 prior deterministic gameplay assertions and 26 audio-policy assertions
also passed against this branch. Their scope is model regressions rather than
native PhysX collision coverage.
