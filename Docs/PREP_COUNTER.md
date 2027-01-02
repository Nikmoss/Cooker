# Right prep counter and additional ingredients

The existing station remains the same. A matching marble worktop joins its
right edge at local/world x=1.00 m and extends to x=1.90 m, with the same z
range (-0.656 to 0.824 m) and the same physical support height y=0.05 m.
The new **Right prep counter** has a real, enabled, non-trigger BoxCollider;
cabinet fascia, pulls and thin maple board dressing have no colliders.
Dropping, stacking, cutting and moving food between this worktop and the
original pans therefore use exactly the existing physics/placement planner.
The camera is still 60° down, 56° FOV, now at (0.43, 1.94, -1.09) to include
the extended work area.

## Four new raw supplies per station

| Ingredient | Game mass | Proxy dimensions (x/y/z, metres) | Starting center x/z |
| --- | ---: | --- | --- |
| Chicken breast | 220g | .23 / .065 / .14 | 1.23 / -.27 |
| Salmon portion (skinless) | 180g | .22 / .05 / .14 | 1.65 / -.27 |
| Carrot | 105g | .25 / .075 / .075 | 1.27 / .22 |
| Onion | 140g | .135 / .125 / .135 | 1.65 / .22 |

Each is a scene-authored ordinary **FoodState + Grabbable + BoxCollider +
original cube renderer + FoodVisual** root. The data is configured before
Awake, no special spawn/capture order is required. The four IngredientData
assets live in `Assets/Assets/_Game/Food/{Chicken,Salmon,Carrot,Onion}Data.asset`.
They use the existing temperature, moisture, browning, rest, cut and
seasoning rules unchanged. Their raw/mid/cooked/browned palette and game-time
temperature ranges are visual tuning, not real-food safety guidance.
Fat is not routed into the steak-specific beef-fat rendering slot. No new
ticket or scoring changes; a new ingredient only affects the current plate
score if actually placed onto the plate (normal unordered-food penalty).
Unlike a replenishment system, these are finite portions per station;
the existing clean-station/restart scene reload restores them.

`IngredientData.Appearance` explicitly separates visual presentation from
composition (auto fallback preserves older saved assets). `FoodVisual` and
the existing `SteakFat.shader` retain the prior Steak and Potato branches.
New visual silhouettes are a tapered chicken breast, trapezoid salmon fillet,
tapered carrot and rounded onion bulb. Their original-coordinate patterns
retain pale salmon chevrons, white chicken fibers, carrot skin/core and onion
skin/rings on slicing, with data-driven browning and interior colors.
The same physical proxy and cut volume remapping remain authoritative.

## Validation

- Isolated checkout base: realistic-food-art 17a2ef6; 315/315 existing
  deterministic thermal/scoring/art-state checks pass.
- Structural checks: all scene and food YAML parses; all new local scene IDs
  unique and new components refer to their correct owners and data assets.
  Original serialized scene documents unchanged except the intentional
  camera position + appended scene roots. No recipe, fluid, Pan, LiquidPourer,
  control, or thermal-rule files modified.
- All existing and new food proxy AABBs project completely inside the
  16:9 and 4:3 camera frusta (the furthest salmon corner normalized x=.977
  at 4:3). Original pan/supply centers remain visible.
- C# tree-sitter parsing: no syntax errors.
- Integrated source `1155740` passed 25/25 actual Unity GPU counter checks;
  all four can be grabbed/placed on the connected worktop, cut and heated
  by existing mechanics; carrot mass after cutting and chicken real Space
  seasoning verified. No console errors or warnings. The final fluid-only
  visual polish preserves these four ingredient sources.
- Game technique tests with 25g shallow oil, broad sides seared to .5,
  then butter and active basting: chicken core74°C at ~114.2s, crust .82/.50;
  salmon core63°C at ~87.4s, crust .79/.50 across 30/60/120 fps.
  No new ticket requirements or real-world cooking advice.
