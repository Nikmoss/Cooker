# Realistic food art pass

Branch `feature/realistic-food-art` starts from `integration/cooker-testing-speeds`
(the stable steak fat / thermal / controls version). Tutorial and sauce remain
separate. This pass intentionally leaves cooking rates, ingredient mass, order
scoring, input and collider-based placement/cutting unchanged.

## Reference direction

Warm, natural, stylized realism: the user's provided close-up of plated steak
on dark ceramic, warm soft indirect kitchen lighting, polished light marble and
brushed/copper metal. Real food photography observations (used for artistic
reference, not copied into assets):

- [Pan-seared ribeye cross section](https://itsonly.recipes/view/traditional-pan-seared-ribeye-steak):
  irregular dark caramelized crust, pink fibrous center, subtle gray/brown
  transition and moist fat edges.
- [Ribeye slices, Pat LaFrieda](https://shop.lafrieda.com/products/mishima-reserve-ultra-grade-american-wagyu-boneless-ribeye-steak-4-pack):
  distinct seared surface and pale branching marbling on the pink cross section.
- [Russet potato photo and raw cut](https://www.delish.com/food/a63468249/types-of-potatoes-and-how-to-cook-them/):
  mottled warm peel, subtle shallow eyes and creamy cut flesh.
- [Golden skin-on fries](https://epatantepatate.ca/tout-sur-la-patate/categories-de-patate/russet):
  uneven caramelization, retained peel, porous fry crust and pale golden edges.
- [Food window lighting](https://lightroom.adobe.com/academy/genres/food/window-light):
  side/back key, reflector fill and shadows that reveal texture.
- Seasoning-specific photos and implementation notes: [SEASONING_ART.md](SEASONING_ART.md).

No reference photograph pixels are included in the repository. The kitchen
surface and separate organic food-detail and ceramic texture maps are original procedurally authored
assets; source generators are under ArtSource.

## Shape and texture

`FoodArtMesh` clips a smooth irregular original steak/potato shape against each
piece's normalized original-volume slice bounds. The six submeshes are still
in FoodState.Sides order. Fresh cuts expose flat faces inside the organic
shape; rounded outer geometry, skin and original-volume marbling follow the
slice, including repeated cuts. A fallback bevel keeps an otherwise invisible
corner sliver (still real mass in the gameplay proxy) visible. Dynamic mesh
uses 17×17 perimeter-biased samples per face; no new collider, no change to
FoodState mass, heat transfer or cutter alignment. Butter stays a beveled block.

The URP food shader uses separate original muscle/flesh detail maps, tangent
normal maps, peel map, and packed crust information (R shade, G contact
variation, B char/roughness propensity). A dedicated soft cut-muscle map avoids wood-like exterior striations on the exposed center. Color, normal and smoothness change
gradually with each measured face's browning, moisture and peak temperature.
Dark crust areas grow unevenly rather than replacing an entire side with one
flat color. Fat keeps its independent mask and actual remaining amount. Actual fat contact/basting also leaves a visual-only oil film that fades on rest or washes off in water; a cut face is initially uncoated. The liquid surface uses a smooth visual mesh instead of a low-sided primitive, while pan depth and contact logic stay unchanged.

### Gray band

`FoodState.GrayBandDepth` is a visual-only, time/temperature-dependent
penetration proxy (in meters). Surface thermal exposure above ~62°C adds to
squared penetration depth. It persists as the real thermal state cools and
advances during hot carryover. Cutting offsets the inherited depth by the
actual distance moved into the original face. The food shader renders a thin
dark crust rim, adjacent curved, uneven gray-brown denatured band and center color from
historical core temperature. It uses independent directional measurements so
one hot face does not prematurely gray the opposite face. This is a compressed
game-time approximation, not a cooking/food-safety simulation or thermal FEM.

## Try it manually

- Observe the raw steak and potato, sprinkle salt and pepper using the existing
  shakers, and rotate the steak. Check that grains on curved surfaces and the
  meat fat edge are visible without hovering.
- Cook the original steak as usual (sear each side, butter/baste and rest).
  Crust develops dark caramelized patches and fine surface structure. Once the
  core is in the medium-rare range, cut across the steak. Rotate a slice to
  view a cut face with pink center, gray-brown band and a narrow darker rim.
  A deliberately overcooked steak should have deeper gray/less pink.
- Cut the potato vertically and horizontally using the same controls. Outer
  pieces retain peel while newly cut flesh is cream. Deep fry as usual to
  watch gold color, browned patches, tiny blisters and crisp edges.
- After cooking try fresh finishing salt and pepper. Check that seasoning
  still scores using the original doses; the visuals are independent.
- Reload a ticket (Enter or Backspace) and verify clean ingredients and
  unchanged gameplay controls.

## Deterministic validation

- 315/315 thermal/food/gameplay checks, including all 279 prior assertions and
  36 gray-band/oil-film checks across 30/60/120 FPS. At a 70 second first sear the
  heated face reached a 3.83 mm band and the opposite face 0.00 mm at all three
  rates. Prolonged sear thickens it; resting and cutting preserve the history.
  Verified actual fat contact, coating decay, cut inheritance, and washing.
- 24/24 separate seasoning visual-state checks (including cut partition,
  dissolution, pepper toasting, and fair eviction of salt/pepper samples), with unchanged original seasoning scoring.
- C# syntax parse and Git diff check clean across the integrated source.

## GPU Play Mode validation and tuning

Actual Unity 6000.3.19f1 on Windows GPU, isolated checkout. The art pass
went through multiple actual renders, not only compilation: seasoning mesh
particle spikes and salt/pepper cap starvation were discovered and replaced
with explicit bounded world-space grain meshes and fair eviction. Ceramic
normal strength, water alpha/specular, meat cross-section, curved band, russet
peel, and warm/reflection lighting were tuned from the observed screenshots.
The first shelf replacement accidentally referenced a Unity static-batch mesh;
the final cloth uses a true 486-vertex unit mesh independent of static
batching, with verified physical fold sizes and no colliders.

- Source `f306c33`: 27/27 full three-ticket service checks, first actual steak/
  fries 100/100, deliberately bad second 0/100, medium-well 100/100 at
  69.73°C, shift average 67 and clean reset.
- Source `12e8932`: 20/20 focused GPU food checks after final potato skin/shape
  tuning, no shader/compile/runtime errors or warnings. Verified 16 potato
  pieces with all six valid finite submeshes in the original gameplay proxies,
  actual frying to ~92.7°C in 30.5 s, and representative actual steak
  preparation to ~58.1°C in 156 s. Final garnish showed hundreds of bounded
  salt and pepper grains, with actual sub-2 mm edges, no spikes or starvation.
- Actual medium-rare steak rested to ~60.3°C and was sliced using the original
  cutter. A separately re-heated slice reached 78.0°C after another 40.9 s;
  the band thickened and the interior browned/tan. This was real simulated
  heat/cut history, not manually assigned shader parameters.
- Final source `05b088f` changes only the linen fold mesh from `12e8932`.
  21/21 actual focused checks passed on this exact final source; zero failures,
  runtime errors, warnings or shader errors. Verified the three new folds are
  each 486 vertices, 768 triangles, exact unit local bounds, correct visible
  dimensions, no colliders; the five-plate stack fits the ledge. Actual slicing
  into eight thinner pieces retained seasoning and valid submeshes. The final
  plated showcase used five of those slices, at real 60.28–60.30°C rested cores,
  and real fries. A thinner piece re-heated to 78.09°C in 21.7 seconds with
  5.10/4.91 mm broad-face gray-band depths.

Close-up plate photos are actual gameplay-cooked ingredients staged with
test-only camera framing and display placement/rotation, not a concept image.
The ordinary gameplay camera and all original interaction proxies remain
unchanged. No new food, physics, emulsification, sauce or campaign mechanics
were added on this branch. A manual human playtest is still worthwhile.
