# Final visual and audio polish

This branch builds on `feature/advanced-mixing`. It changes presentation and
feedback without changing ingredient quantities, heat simulation, recipe scores
or the original camera framing.

- Kitchen camera retains HDR, high-quality SMAA and existing URP global volume.
  Neutral tonemapping and subtle bloom (threshold 1.25, intensity .15, scatter
  .38, quarter resolution, 4 iterations) preserve the readability of meat color
  and crust. Neutral-white balance, subtle contrast/saturation, restrained vignette
  and existing SSAO refinements add contact without aggressive grading.
- The thirteen original procedural foley clips cover actual accepted bottle and
  jar flow, egg cracking/peeling, splash accents, manual whisk, stand mixer motor,
  flour and crumbs, wet dipping, plate serve and quiet room tone. The current
  kitchen sounds remain. Mixer loops stop when the dock is empty; accepted
  transfer and successful dips drive sounds, not merely pressing a key.
- Ingredient transferring jars display actual accepted liquid streams or bounded
  flour/sugar meshes from the jar mouth to the confirmed destination. No stream
  when full, blocked, empty, not held or released. No visual effect creates mass.
- The same original illustrated characters now display disappointed expressions
  at scores below 75; normal portraits remain for arrival and successful grades.
- The menu's recipe handbook now keeps the nine foundations and adds six mixing
  and prep recipes on the second tab, with updated controls.

Use the actual Kitchen view and judge subtle bloom, neutral countertop, food
color, reflections and shadows rather than expecting dramatic lens effects. No
depth-of-field or blur is introduced. Post-processing is intentionally restrained
so raw/pink/golden/burnt states remain distinguishable.

## Validation
Exact production source candidate `cb8f5b46fe0835d489e05340bd9b6f31ca8df118`
compiled in Unity 6000.3.19f1. A native focused harness passed 70/70 with zero
errors or warnings: imported 13 AudioClips, eight-shot pool, one room loop,
accepted/rejected jar/bottle/crack/dip events, actual M and N playback and
unscaled-time fade to silence, loaded alternate portraits and 15 recipes,
active HDR/post-processing/Bloom, reset and cooking/service. GPU captures
confirmed the new lighting and the real stream and plated golden chicken.
The integrated deterministic gameplay suite retained all 698 checks, plus
83 original waveform and 26 audio-policy checks. Listening by ear still
requires a human playtest: playback, source gain and clip properties were
verified, not subjective sound quality.
