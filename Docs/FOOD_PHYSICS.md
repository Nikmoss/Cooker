# Solid-food drop and stacking

Based on the fully Unity-validated `feature/feel-polish` branch. This is a
separate experimental presentation/interaction change, not a change to the food
chemistry or cooking model.

- Native second LMB press releasing ordinary solid food onto a valid counter, cutting board,
  plate or another food starts a short genuine Unity Rigidbody drop. Original
  collider, mass in grams converted to kg, normal gravity, continuous collision
  detection, bounded solver damping and real support/contact determine where the
  food comes to rest. No new ingredient or mass is created.
- The existing preview validates the landing and multi-piece formation first.
  The actual held height is preserved, including full scroll lift and group clearance.
  Group releases keep spacing and use real collision; removing the lower food
  wakes directly supported ingredients so they can descend onto the remaining
  supporting surface. No collision simulation occurs while a player holds food.
- To keep slicing and side-specific heat reliable, rotation remains constrained
  to the player's chosen orientation. A stable supported body settles back into
  ordinary deterministic food ownership; tiny vertical contact gaps are removed.
  A three-second recovery guard restores a valid supported position rather than
  losing food. Cutting pauses while the target moves. Serving waits only for
  moving food above the plate footprint; unrelated board drops do not block service.
- Programmatic placement, specialty egg forms, liquids, cookware and direct
  placement into the pans retain the exact approved existing interaction.
  Full tumbling, fracture, deformable solids and pan/utensil physics are not
  part of this first pass. The branch remains separate for player feedback.

## Native Unity validation (Unity 6000.3.19f1, Jan 2 2027)

Initial candidate 45bfa520: 81/81 diagnostic assertions, zero runtime errors
or warnings. Two usability issues were deliberately reproduced: a maximum-lift
release jumped downward 0.36m before gravity took over, and unrelated food
motion on a board blocked serving. Both were fixed.

Corrected candidate 39988d3e753b1d04bbf1a9c0d7af9fa235801547:
98/98 native Unity assertions passed, zero runtime errors or warnings.
Actual virtual mouse/keyboard through the Unity Input System exercised the
first and second LMB clicks, scroll and Shift+LMB rather than directly
calling deterministic placement for physical drop tests.
- Default drop: no position discontinuity; settles in 0.46s.
- Full 0.60m scroll lift: held and release Y both 0.7100m (zero snap);
  genuinely falls and settles in 0.60s.
- Three solids stacked at exact contacts; both upper pieces settle after
  bottom removal in 0.36s. Recut after settling preserves mass.
- Six gathered pieces release through genuine rigidbodies, no height snap,
  settle in 0.44s; no leaked body components.
- A genuinely airborne food above the plate prevents serving until it
  settles (0.42s); an unrelated airborne potato over the board does not.
- Pan placement, shell/egg crack, bowl docking and reset retain prior behavior.

Full actual Unity service regression: 27/27 checks passed, 100/0/100
customer scores and average 67, correct reset, zero runtime errors. This used
the deterministic fixture placements to isolate the thermal/service regression.
Combined corrected native results: **125/125**.

The lower occluded stacked piece was selected through the actual production
pickup entry point to ensure precision; normal physical releases exercised
native input. This is native engine evidence, not a human subjective playtest.

The earlier cloud suite passed 29/29 policy assertions, 698 gameplay and
26 audio-policy regressions. The corrected policy harness contains updated
full-height cases; its net8.0 run on Windows was unavailable due to absent
.NET 8 reference packs. The actual corrected Unity runs above verify runtime behavior.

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
6. Serve while an ingredient is mid-flight above the plate: it should wait; retry
   after settling. A board-only drop should not block serving.
   Test the normal steak/fries order, Backspace reset and Free Cooking.
7. Verify no Rigidbody/physics warnings or leaked components after repeated drops.
