# Prep interaction polish (Issue #2)

Base: Unity-validated feature/food-physics (071e2625). The new prep branch
retains the cooking, mass, physical drop and ticket scoring baseline.

## Player controls

- The virtual cursor is 2.2x the previous default gain. Use **- / +**
  (including numeric keypad) to reduce or increase it in 0.25 steps, bounded
  to 0.65–4x. The current session setting survives kitchen reloads. The
  separate free-rotation speed, knife aiming and menu mouse handling are unchanged.
- Pick up the large mixing bowl and move it near the mixer base. The upright
  bowl snaps to the center of the base; drop with the second LMB press. A
  persistent status announces whether the dock is empty, ready or running.
  With the bowl correctly seated, **N** starts/stops anywhere in the kitchen,
  including while holding a jar. No exact pointer raycast is required. Removal
  of the bowl stops the motor. A blocked or upside-down bowl does not falsely dock.
- Fill the wash tray with real beaten egg using the existing bowl and Space.
  Place food with LMB into the flour tray so the lower face actually contacts
  it. Pick up, F flip, and LMB drop again. Repeat in wash and crumbs. The old
  Space-to-coat shortcut is no longer needed or used. Idle contact and hovering
  consume nothing. Flip or free-rotate to coat an additional face.
- Double coating: flour → wash → flour → wash (then optional crumbs) on each
  face. Second layers need the prior wet/dry layer rather than arbitrary new
  grams; a third layer cannot consume more. Source flour and actual egg mass
  are finite and each cut preserves relevant constituents.
- For water-flour batter, use the large mixing bowl: 100g flour and about 120g
  water (pour using Space), then M whisk or N mixer until Batter. Place the bowl
  on the counter; drop the raw food onto it, flip and redrop to coat both faces.
  Actual proportional flour/water are removed from the bowl and retained in
  a distinct coating, not in an invented egg wash. Fry normally. A drier
  flour-water mix continues to make dough.

Recipe book and controls were updated (16 recipes total).

## Validation

Integrated deterministic model checks: 788/788, including 166 breading,
46 mixing, 31 drop-policy and previous gameplay, layout, trajectory, seasoning,
egg, thermal and audio-policy regressions.

Exact source candidate 0de7e52744c6bfbd2df0bef2283d0b6dae753448 compiled in Unity.
Focused native Input System/PhysX run: 136/136. Cursor gain measured 2.2x and
minus/equals/numpad controls succeeded; old egg bowl provided genuine 54g
beaten wash. Actual supported face contact used 2.737g flour and 4.669g wash
per broad chicken face per layer, completed both layers, rejected third
and did not consume on idle or hover; distinct layer coating and source mass
were conserved. Real native flour/water transfers yielded 221.6g batter
(100g flour + 121.6g water); actual M mixing reached .902 progress. Dropping
and flipping in the bowl coated only the contacting face and retained the
actual component ratio. Physical cutting after settling preserved mass;
double-coated chicken fried golden, plated and reset restored the ingredients.

Separate actual controls/mixer rerun: 64/64. At the hidden editor's
640x480 viewport, a native mouse delta of (30,18) produced movement
(8.67,5.20), (29.33,17.60), and (53.33,32.00) at .65, 2.2, and 4x
respectively. A 75mm offset bowl snapped to center; N worked both far away
and while holding a jar; removal stopped, re-docking resumed on N, blocked
and inverted bowls rejected, meringue and real portion succeeded.

Full actual service regression passed 27/27, scores 100/0/100, average 67.
Combined **227/227 native Unity checks** with zero runtime errors/warnings.
Camera-only GPU captures show correct face-specific coating and genuine fried
food; the uncoated side faces are intentionally still visible. The current
face boundary is sharp; irregular transitions are a future art polish. The
hidden editor did not capture actual IMGUI status labels or run a separate
native resolution test; calculations normalize pointer travel by screen height.
