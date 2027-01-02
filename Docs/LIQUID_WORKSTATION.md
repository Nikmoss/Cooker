# Local liquid motion and extended workstation

Branch `feature/liquid-workstation` builds on the verified realistic-food-art
branch. Tutorial, original integration and sauce stay separate. The new
right prep counter is described in [PREP_COUNTER.md](PREP_COUNTER.md); bottle
controls and trajectory are detailed in [BOTTLE_POUR.md](BOTTLE_POUR.md).

## Try it manually

1. Place butter in the hot skillet near one edge. The first accepted melted
   grams create a local glossy puddle beneath it; that puddle grows and spreads
   across the pan rather than instantly drawing a full uniform disk.
2. Pick up the oil or water bottle and hold SPACE when hovering above the
   intended vessel. The actual bottle visual tips, a shaped stream descends
   under gravity from its neck, and the receiving spot ripples/splashes.
   Release SPACE or move away and the transfer stops. Food already in the pan
   can intercept the stream; the accepted liquid runs into the same vessel.
   A full vessel or blocked/outside aim does not consume any supply.
3. Drop a food piece into the cold water pot. Its entrance creates a visual
   impact even before boiling; stationary food does not repeatedly trigger
   splashes. Re-entering the liquid causes a fresh impact. Existing hot
   water/fat reactions and hot-food bubbles retain their behavior.
4. Use new chicken, salmon, carrot and onion from the right counter with
   normal pickup, cutting, seasoning, sear, simmer, fry and plating controls.
   The original orders and scoring rules remain unchanged.

## Simulation

- Two conserved vessel-local 25×25 depth fields, one for water, one for the
  aggregate fat phase. Authoritative grams, global depth, capacity, heat
  balance and water evaporation retain the existing Pan logic. Deposits are
  placed into a small contact footprint and symmetric neighbor fluxes advance
  at a fixed 60 Hz simulation step. A surface-tension threshold keeps a trace
  residue localized; larger quantities gradually approach an even film.
- Liquid contact uses the local heights and phase ordering, so a shallow
  puddle does not grant wet contact across the entire skillet. Deep authored
  fryer and pot retain uniform initial coverage. Local rendering/contact are
  bounded by the vessel depth limit.
- Smooth circular mesh sampled from the local height field, clipped on
  thin-film boundaries, with damped travelling impact ripples and small
  cosmetic ambient waves. Full surfaces share 1,201 mesh vertices rather
  than duplicating 6,960; samples/parameters are cached, refresh is throttled
  to ~15 Hz and settled cold layers skip repeated rebuilds. The art has no
  colliders or authoritative mass.
- Bounded gravity-falling splash droplets on impact. The original hot
  reaction bubble and audio controllers still own temperature-related effects.
  Droplets are presentation only; their mass is not duplicated/lost.
- Bottle visual rotates in a scale-compensated child, leaving its physical
  root and placement planner unchanged. Actual neck measured from imported
  art, and a ballistic gravity trajectory/obstacle trace determines its
  accepted pan impact. Width follows flow. Capacity acceptance determines
  transfer and whether the stream exists.

These are game-time shallow-vessel approximations, not a fully coupled
fluid-dynamics/SPH solver. They do not model free spills onto countertops,
fluid inertia in a movable pan, precise emulsification/vapor chemistry or
persistent floating food displacement. No real-world cooking/safety advice.

## Deterministic validation

- All 360 thermal/food/gameplay checks across 30/60/120 fps, including the
  prior 315, 33 spatial-flow/impact checks and 12 new meat-recipe checks.
- 13/13 trajectory checks (ballistic landing, invalid aim and mass transfer
  contract); 24/24 prior seasoning appearance checks.
- First Unity GPU-focused source demonstrated an actual 1 g melted butter
  deposit covering ~10% of the pan, 3.412 mm local depth vs zero opposite,
  growing to full shallow coverage at 30 g. A half-gram residual remains
  visible after 13 seconds. Water/oil separate and all amounts conserved.
- Actual bottle SPACE pouring and food interception: first transfer ~4 g
  per 0.05 s at 80 g/s, exact mesh endpoint alignment to neck and accepted
  impact, no transfer or ghost stream on blocked/outside/full pan. Cold
  food entry showed 11 live gravity-falling droplets across the first
  four 60fps frames and a single impact sequence increment; food re-entry
  creates another. Hot water into oil generated a separate heat reaction
  while total liquid + evaporated water balanced.
- Fat films now use alpha-weighted specular, amber transparency and thinner
  visual opacity at low depth. Butter foams in warm/hot local wet areas;
  bubbles no longer appear over dry cast iron or at a ghost uniform height.
- New meat supplies use the same rules without beef-fat routing. A
  deterministic balanced technique (25g shallow oil, sear both broad sides
  to ~.5 browning, add butter and actively finish/baste with regular flip)
  reached the chicken game target 74°C in ~114 s, crust .82/.50; salmon
  game target 63°C in ~87 s, crust .79/.50. Holding high heat indefinitely
  on one face can burn them; no new scoring ticket was added.

## Actual final Unity validation

Unity 6000.3.19f1, isolated Windows GPU playtest.

- Source `1155740`: 25/25 prep-counter checks, all supplies visible and
  pickable, real support y=.05m, expected masses and six finite submeshes,
  carrot cut conserved mass, real SPACE seasoning on chicken, all food
  transported using production placement to cookware and cooked. Existing
  recipes do not score unplated supplies; plated extras incur the existing
  penalty. Backspace restores raw masses, shapes and doses.
- Source `c55d7c3`: final 30/30 actual fluid checks, zero runtime/shader
  errors or warnings. The pot naturally cooled before the cold-drop test;
  it was 20.17°C when the splash occurred. Peak 11 live particles, no
  repeated splash while stationary. Optimized full surfaces have 1,201
  vertices / 2,320 upward triangles. Butter first 1g coverage 9.98%,
  30g coverage 100%, 0.5g trace remains 15.87% covered after 13s. Actual
  bottle trajectory, food interception, volume and hot water/fat reaction
  all passed; final visuals inspected on GPU.
- Same source `c55d7c3`: 27/27 full-service checks, unchanged steak/fries
  100/100, intentionally bad order 0/100, medium-well 100/100 at 69.73°C,
  shift67, clean Enter/Backspace reset including new supplies.

Only documentation and deterministic harness additions follow this tested
production source.
