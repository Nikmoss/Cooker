# Deep-fry cooking and bubble refinement

Baseline: integration/cooker-testing-speeds `3fb90eb`. The user requested actual vertical and horizontal potato cuts and better deep-fryer bubbles.

## Baseline actual Unity 6000.3.19f1

Real Kitchen scene, actual Cutter.Piece with production ray/axis/cut-range logic and GrabController.Rest physics. Four coarse pieces from one vertical and one horizontal cut (25 g each), and sixteen thinner pieces (6.25 g each) from further cuts. Mass was conserved and all six faces were submerged. Synthetic C key was not reliable, so the actual Cutter method was used directly rather than prefabricating fries.

| Cut size | Core 88°C | Core 95°C | Core 99.9°C | Golden crust 0.5 |
|---|---:|---:|---:|---:|
| 6 × 12 × 6 cm | 25.7s | 28.1s | 29.8s | 43.4s |
| 3 × 12 × 3 cm | 12.8s | 14.0s | 14.9s | 30.5s |

The original heat rule accelerated the core toward hot oil (180°C), then instantly clamped to 100°C. The revised rule makes the moist core **approach** its liquid-specific limit instead. Surface temperature still responds to the hot oil, allowing browning. Steak and basting in butter are not capped and their timing is unchanged.

## Candidate numerical C# validation

| Cut size | Core 88°C | Core 95°C | Golden crust 0.5 | Too-dark threshold 1.3 |
|---|---:|---:|---:|---:|
| 6 × 12 × 6 cm | 49.5s | 70.5s | 43.4s (core 84.6°C) | 68.9s |
| 3 × 12 × 3 cm | 24.7s | 35.2s | 30.6s (core 92.7°C) | 54.9s |
| 2.5 × 2.5 × 10 cm | 20.6s | 29.3s | 28.4s (core 94.5°C) | 52.6s |

The thick piece can become golden before its core is ready (~6s additional), while thin fries are ready sooner. Both have a viable removal window. These are game simulation seconds, not real-food cooking advice.

## Bubble baseline (actual Unity data)

- 180°C empty oil: 20 particles/s.
- 4 wet pieces: 2,021.6/s; dry: 581.6/s.
- 16 wet pieces: 8,026.4/s; dry: 2,266.4/s; active particles saturated the 1,000 cap.
- Particle y approximately 0.25, below the oil surface y=0.27. Fixed central sphere footprint radius ~0.105 vs fryer radius ~0.25.
- These were measured particle data, not a rendered visual judgement.

## Bubble refinement

Manual world-space emission using the existing particle material and size/fade-over-time setup. Spawn near the edges of actual submerged food, clamped within the pan, just below the real liquid surface. A low ambient rate samples the whole surface. Mixed sizes, rise speeds and lifetimes produce short bubbles instead of stationary uniform sphere emission.

Strength is area-weighted (submerged face area, surface moisture, a small residual core steam term), heat-dependent and smoothly damped. Empty oil at full heat emits only 1.5/s; water has stronger boiling background and butter a mild foam background. Food activity declines as moisture is exhausted, rather than counting a fixed amount per face. Maximum 240/s and 400 live particles per emitter prevent saturation. VFX uses independent randomness and does not change gameplay state.

References: [Unity particle emission position](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystem.EmitParams-position.html), [ParticleSystem.EmitParams](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystem.EmitParams.html).

## Validation checklist
- Cut full potato through x and z, place all four pieces in a preheated fryer at 180°C: golden exterior appears first, wait for the core ≥88°C; remove before over-browning.
- Further divide into 16 pieces and ensure mass conservation, faster but non-instant core cooking and a useful window before burning.
- Verify cold/empty/wet-multiple/dry/removal bubble rates, live particle cap, world-space distribution and upward movement at oil surface. Check boiled water and melted butter visuals.
- Verify steak sear, B basting and reset still work.
- Headless particle data proves logic and positions; a manual visual-quality check is separate.
