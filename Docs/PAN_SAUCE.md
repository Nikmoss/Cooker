# Pan sauce prototype

Branch: `feature/pan-sauce`, based on integration/cooker-testing-speeds (steak fat).
The tutorial and integration branch are unchanged.

## Try it in Kitchen

1. Cook a steak normally and move it out of the skillet to rest. A little
   rendered beef fat and/or melted butter can remain in the pan. Alternatively
   try the stock alone to learn the reduction.
2. Pick up the amber **Beef stock Bottle** next to the oil and water bottles.
   Hold Space while hovering over the skillet (H) until about 100 g have been
   poured; this is roughly 1.25 seconds at 80 g/s. Stock cannot be poured into
   the pot or fryer in this first iteration.
3. Switch the skillet to Medium with Shift+H (cycles High → Medium → Low).
   Watch the amount, color and stage: Thin → Silky → Thick → Over-reduced.
   For 100 g stock + 12 g beef fat + 8 g butter, the simulation reaches 100%
   quality at approximately 38 s on Medium. Switch off at Silky; higher heat
   reduces faster but can scorch the concentrated residue.
4. Pick up the silver **Sauce Spoon** at the front-left of the board.
   Hover its bowl over the sauce and hold Space to scoop up to 20 g.
   Move the bowl over an exposed spot on the plate and hold Space to pour.
   Drag the bowl while pouring to create more than one patch. The plate shows
   the total sauce mass and its quality. A full spoon does not take more;
   outside the skillet and plate, the spoon retains its contents.
5. The existing tickets are unchanged. The garnish is independent of the
   current score so the new mechanic can be explored without changing recipes.
   Restart with Backspace for a fresh station.

## Model

- The stock contains 8% nonvolatile dissolved solids and 92% water.
  Water, stock solids, butter, oil and rendered beef fat remain separate
  quantities. The first prototype uses a visually blended sauce and takes a
  representative mixed scoop; it does not simulate emulsification chemistry.
- Evaporation removes only water. Concentration controls thickness/color:
  18–26% dissolved solids of the water+solids phase is the ideal window.
  Excess fat penalizes quality, and concentrated stock at high heat can scorch.
  Diluting thick sauce can rescue consistency, but cannot undo scorched solids.
- Spoon and plate transfers are proportional to composition; the amount accepted
  is subtracted from the source, not generated. Plate patches are spatially
  quantized to avoid growing a GameObject every frame.
- Bare plate placement only for now. Garlic, shallots, herbs, wine, fond,
  seasoning in liquid, true emulsification, and coating moving food are later
  extensions. Sauce quality is a prototype metric, not a real cooking standard.

## Deterministic validation

`dotnet run --project Tools/ThermalHarness/Harness.csproj`: 327 passing
assertions, including all 279 prior assertions and 48 sauce assertions across
30, 60 and 120 FPS.

- 100 g stock + 20 g mixed fat: Medium reached 21% concentration in 37.5 s,
  remaining 58.1 g, quality 100%.
- 100 g stock alone: High reached 21% concentration in 21.7 s, remaining
  38.1 g, quality 100%; prolonged high heat scorched the remaining sauce.
- Verified mass conservation across pouring, reduction and scooping, stock
  rejection by fryer and full vessels, unburnable recovery restrictions,
  off/low/medium/high heat, plate transfer composition math, and unchanged
  steak/fry/fat/seasoning/service simulation.

## Actual Unity validation

Unity 6000.3.19f1, Windows GPU Play Mode, isolated checkout of source
`d69dae9bc96b018219256864ab719f1ca2caaec1`. 59/59 checks passed;
no compile, shader or runtime errors. The first run exposed an invalid
MonoBehaviour field initializer and reversed imported spoon bowl axis; the
final source fixes both and was retested.

- 33 focused checks: actual stock bottle and spoon creation, art alignment
  (bowl and fill within 3 mm), real virtual keyboard SPACE pouring and
  scooping, partial and full plate transfers, mass/quality conservation,
  no stock in fryer/pot, invalid plate locations, independent sauce patches,
  reset, and over-reduction/scorch/dilution. Medium took 37.35 s and High
  21.75 s to reach 100% quality under the tested recipes.
- 26 full-service regression checks: first steak/fries 100/100, deliberately
  bad second order 0/100, medium-well steak 100/100 at 69.76°C, shift score 67,
  Enter and Backspace reset supplies, spoon and plate correctly.

Human manual playtest remains the next step.
