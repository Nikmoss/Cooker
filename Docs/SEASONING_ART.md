# Seasoning appearance / food surface grains

This independent art change preserves every authoritative dose, spray direction,
pulse interval, six-face score and cooking rule. It only changes the visual
representation of sampled ray hits.

## Visual design and photographic references

- [Raw seasoned steak close-up](https://themeatstick.com/blogs/tips-recipes/steakhouse-at-home-valentines-day-steak):
  contrasting coarse angular salt and varied dark pepper on red meat, with
  modestly varied grain sizes rather than uniform round white dots.
- [Finished cut steak reference](https://www.thetakeout.com/1880879/flaky-salt-steak-finishing/):
  finishing flakes and cracked pepper over a browned crust, with a mostly
  visible meat surface.
- [America's Test Kitchen — salting twice](https://www.americastestkitchen.com/articles/3355-the-easiest-way-to-make-steak-taste-even-better-salt-twice):
  pre-seasoning and the final dry crystalline garnish are visually distinct.
  No reference image is copied into the game.
- [America's Test Kitchen — seasoning technique](https://www.americastestkitchen.com/articles/5583-why-seasoning-your-steak-like-a-chef-isnt-just-for-show):
  coarse grains distribute and wet surface salt gradually dissolves.

## Implementation and gameplay

- Existing spray raycasts and the visual PRNG call sequence are retained.
  A bounded subset of the hits is recorded on the food in normalized local
  collider coordinates; the visual hit is ray-projected on the corresponding
  submesh of the actual organic art mesh.
- Deposited angular salt flakes and chunky pepper chips are procedurally
  generated low-poly geometry, rendered in one explicit world-space dynamic
  mesh per shaker using a dedicated opaque URP vertex color shader. Airborne
  grains still use billboard particles. Settled mesh-particle rendering was
  rejected after a real GPU run exposed stretched triangle artifacts; it no
  longer depends on particle scaling or packed rotation/vertex streams. Warm white to ivory salt and
  brown/black pepper color and irregular size/orientation vary by sample.
- Heat and moisture progressively shrink and dull salt; dissolved samples
  are removed. Pepper darkens under actual heat exposure. Cooling does not
  undo either process. Fresh finishing grains have their own age and don't
  inherit the historical heat of an already cooked face.
- Food-root-local samples follow rotation, shrinkage and pickup. Splitting
  a piece remaps only the samples physically present in each child interval.
  Freshly exposed cut faces never inherit seasoning particles. There are no
  visual colliders, and no new scoring dependencies or per-grain objects.
- Limits: 512 stored samples per food, 960 visible settled grains and 128
  flight particles per shaker. Excess old samples are evicted before newer
  samples. With a full cap, a seasoning below half makes room by evicting
  the other type, preventing starvation after a heavily seasoned first pass. Fine details are intentionally stylized for the overhead camera.
  These visual dissolution timings represent compressed gameplay, not
  a thermochemical diffusion model.

## Validation

Independent .NET test harness (not Unity rendering):

```sh
dotnet run --project Tools/SeasoningVisualHarness/SeasoningVisualHarness.csproj
```

24 focused checks for raw/pan/finished salt, wet vs dry, persistent pepper toast,
stable 30/60/120 FPS aging, one-child cut-plane ownership, repeated cuts,
unseasoned cut face, invalid-axis safety and fair two-seasoning cap eviction. Unity GPU confirmation is required
for the lit geometry, visibility, projection on the upgraded mesh and actual
keyboard spray, movement and cutting.
