# Milestone 3 — Art vertical slice (workstation)

Open `Assets/Scenes/Kitchen.unity` and enter Play Mode. The same three-customer service loop and all Milestone 1 controls remain in place. Press **F1** to toggle food diagnostic stats and see more of the workstation.

## Visual direction

The first production-style station moves the gray-box prototype toward stylized realism: marble work surface, inset burners, professional tiled backsplash, cabinetry, restrained metal/wood accents, and softer neutral-warm kitchen lighting. It is intentionally an interactive prototype, not a fully photorealistic kitchen or a finished campaign.

## Original Blender assets

The editable Blender 4.4.3 source is under `ArtSource/Cooker_Workstation_Props.blend`. The source generator, `ArtSource/generate_workstation.py`, exports individual FBX props (skillet, stockpot, fryer, plate, two shakers, two cruets, knife, spoon) with separate material slots and real bevels, rolled rims and handles. The reproducible surface-map generator, `ArtSource/generate_surface_textures.py`, generates upgraded material maps; run it after the Blender script if recreating the asset set. FBX and textures used by Unity are imported under `Assets/Assets/_Game/Resources/CookerArt`. All authored assets are original procedural geometry and textures, not downloaded model packs.

The Blender source is a model gallery, not the Unity scene. Re-export a single prop at its original normalized pivot before replacing the FBX. Do not edit the physical proxy sizes merely to improve visuals.

## Simulation-safe art

- The original game objects, colliders and root-renderer meshes remain the source of contact, cutting, grabbing, plating and immersion calculations. Decorative FBX children are collider-free and the old proxy renderer is hidden only once the imported art exists.
- Food visual meshes have six independently shaded faces and rounded edges, with tighter bevels on cut sides. Temperature, browning, moisture and the core color still drive their appearance. The cutter still divides the original physical bounds and preserves food mass and thermal/seasoning state.
- URP lit materials use albedo and tangent-space normal detail for food, steel, cast iron and wood. The texture detail is deliberately subtle at the fixed high-oblique gameplay camera.
- This slice does not introduce new recipes, ingredients, timers or campaigns. The controls and judging model remain Milestone 2 behavior.

## Validation

- Unity 6000.3.19f1 on Windows: compiled and rendered the actual Kitchen scene at 1920×1080 (16:9) and 1280×960 (4:3). Compared the original gray-box render with the final art; all grabbable centers remained inside the camera view. Art-only environment and prop replacements have no collision shapes; the original counter/pan/plate/food collider and renderer bounds were checked unchanged.
- 26/26 real Unity scripted checks passed with zero runtime errors. Cutting four pieces regenerated six-face art while preserving proxy geometry, and the active burners displayed blue flames. The original steak + fries recipe physically plated and scored 100/100, an intentionally wrong plate scored 0, and a medium-well steak scored 100; the shift average remained 67. Enter, F1, Backspace and fresh stations worked.
- Actual cooking timings remained unchanged: skillet steak 158.8s (core 59.07°C, main crusts .603/1.017), four coarse fries 49.4s (core 88.03°C, crust .682), medium-well steak 170.2s (core 69.53°C). These are the game's simulation parameters, not real kitchen instructions.
- Existing deterministic thermal/scoring harness: 162/162 passed. Full player build, performance profiling, and human mouse playtesting remain outside this art pass; the next step is Nick's hands-on feedback.
