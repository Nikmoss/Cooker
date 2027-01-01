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

## Candidate actual Unity results (a4d2d3d)

Compiled in Unity 6000.3.19f1 and tested using actual Cutter-derived pieces and physics placement, again with all six sides submerged and mass conserved.

| Cut size | Core 88°C | Golden crust 0.5 | Core 95°C | Suggested removal |
|---|---:|---:|---:|---|
| 4 coarse pieces, 25g each | 49.4s, crust 0.682 | 43.4s, core 84.63°C | 70.4s, crust 1.354 (too dark) | ~49s |
| 16 thin fries, 6.25g each | 24.6s, crust 0.316 | 30.5s, core 92.68°C | 35.1s, crust 0.652 | ~31s |

The 16-piece center approaches 100°C gradually; it reaches 99.9 only at 81.8s, by which point the fries are burned. The 4-piece center reaches 99.9 at ~164s. This is intentional: don't wait for core 100°C to serve.

Particle measures: empty hot 1.50/s, cold 0; after .2s of wet food load 191.85/s total ramping toward the 240/s cap, 33 live (32 around food). Four-piece drying reduced rate to 36.25/s, at core88 to 17.04/s. Sixteen-piece drying reduced rate to 67.35/s, golden-ready to 18.66/s and 7 live, at core99.9 to 1.73/s. Removal returns to 1.5/s background and cooled fryer zero. Particles now cross liquid y=.2700, sampled y=.2675–.2965, positive upward velocity .035–.079, radial footprint bounded .231 below .25 fryer radius. Pot hot empty65/s, wet76.25/s, and melting butter also has a calm foam effect.

Full graphical-batch Unity regression: steak active B 157.7s/core58.07/crust1.013/.603, no B173.6s, dry236.7s, early basting fails as intended. Direct narrow fry 28.3s core94.54/crust.502; boiled23s + fried31.6s core99.50/crust.500. Butter conservation and Backspace reset pass. **Zero runtime errors.**

## Round translucent bubbles: rendered validation

Actual camera rendering revealed the inherited bubble particle renderers used the opaque metalic material, making the new sprites appear as white squares despite the corrected movement. Unity AssetDatabase generated a dedicated BubbleRing material and 64×64 soft transparent ring texture. The new material uses the installed URP Particles/Unlit shader, transparent SrcAlpha/OneMinusSrcAlpha, ZWrite off and vertex Color/UV streams. The three bubble renderers alone use this material; existing metallic surfaces remain unchanged.

A second graphical-batch Play Mode run using the exact new material showed distinct translucent circular rings visibly rising on the fryer and pot surfaces, without squares. The shader was supported and the full thermal/reset regression again completed with zero runtime errors. The material was tested via runtime assignment in an isolated scene, then its three GUID references were serialized in the tracked scene and checked. Manual mouse playtest and Windows standalone build remain separate checks. No change was made to the user's active local checkout.
