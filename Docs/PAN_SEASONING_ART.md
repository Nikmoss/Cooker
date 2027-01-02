# Dry seasoning representation in pans

On demo baseline baa61769, a native three-second salt shaker pass into
12.76234g rendered beef fat accepted/debited .2432g and created 13 almost
white glossy circular surfaces roughly 3cm across. The native rendered-fat
mass stayed unchanged and reaction intensity decayed; these shapes were
generic additive mixture meshes, not actual reaction bubbles.

Only seasoning-only regions (Salt/Pepper/Chili, with no other component)
now render as small, angular, low-profile grains on the local native
surface. Their own region ledger, actual accepted grams, pan capacity,
heat, scoop, and native water/fat/butter/reaction systems stay unchanged.
A real mixture containing any non-seasoning component keeps the ordinary
mixture renderer, including seasoning actually stirred together with
other liquid. Undissolved grains on wet native surfaces remain visually
honest to their still-separate dry ledger, rather than inventing dissolution.
No native bubble emission, liquid impact, foam, or moisture behavior changed.

Each region retains one mesh, at most 48 grain samples and 576 vertices.
Individual samples are <=2.9mm across and <=.78mm tall; the small surface
offset avoids fighting the native liquid mesh. A real splash may temporarily
cover grains. Actual salt, pepper and chili grams only affect visual
sample allocation/colors and never determine accepted or consumed mass.
