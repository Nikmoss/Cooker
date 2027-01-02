# Steak fat mask and rendering

The existing integration branch now adds spatial fat, independent fat appearance, and real lipid transfer to cookware. The tutorial branch remains untouched. This is the foundation for future pan sauce, not sauce implementation.

## Try it in Kitchen

- Raw steak starts at 350g including 35g of modeled solid lipid. Its pale long-side cap and fine marbling are visible in the new URP material.
- Press F1 for diagnostics: solid fat remaining in grams and as a fraction is shown for the steak. Pan readouts separately list oil, butter, water, and rendered fat.
- Sear the broad faces as before; the fatty edge slowly renders. To actively render the cap, pick the steak up, use right mouse rotation to turn its pale long edge down, drop it into a hot skillet and watch solid fat decrease while pan fat increases. Turn it back onto its broad faces, sear both, and finish with butter/B as usual. A 30-second in-game cap pre-sear is a tested alternative.
- Cutting a steak preserves the same original 3D pattern (including marbling in newly exposed interiors). Fat-rich pieces contain more lipid than equal-volume lean pieces. Previously rendered mass does not reappear after cutting.
- Rendered fat is not butter: B requires actual butter as before. Beef fat can mix with butter/oil, remains a separate tracked ingredient by mass, and forms the upper phase if water is present.

These are game mechanics, not real-food cooking or safety advice.

## Implementation

- `FatMaskGeometry` integrates the original normalized steak volume. A 10%-wide +Z cap receives 80% of modeled lipid and diffuse marbling receives 20%. The irregular shader visually approximates that band, with continuous noise defined in original 3D space. Cutting maps each child's local coordinates into its parent's original volume and divides historical/remaining lipid budgets by the same integrated geometric weights. Lean mass is split by volume.
- `RenderFatRule` uses actual hot contact, exposed fatty face area, thermal rendering thresholds and remaining lipid. A hot cap touching the pan renders faster than a broad or lean face. Only liquid actually accepted by pan depth capacity is removed from the steak. The solid loses mass and shrinks slightly with its contact floor retained.
- The new `RenderedFat` LiquidData, transparent golden material, and Pan lipid slot share the existing volume, heat-mixing, phase separation and evaporation contract. Rendered fat never evaporates as water. A small isolated lipid film provides only a small heating-rate change, rather than incorrectly acting like a deep fryer.
- The dedicated `Cooker/SteakFatLit` URP shader retains original meat albedo/normal detail, with a separately driven fat mask, color and smoothness for raw/warmed/browned fat. The visible cap narrows as actual fat is rendered. Cut faces use persistent doneness history rather than the old crust. Non-steak art and root collision/cutting bounds remain unchanged.
- Parameter choices reflect compressed game time and an effective model, not a measured biological tissue simulation. The general relationship between cooking and lipid mass loss is consistent with published studies, e.g. [Gerber et al., Meat Science (2009)](https://www.sciencedirect.com/science/article/pii/S0309174008002350). Spatial distribution and tuning values are game-design assumptions. This iteration does not separately track cap and marbling depletion within an individual piece, grease spillage, or smoke point chemistry.

## Deterministic production-rule validation

279/279 checks across 30/60/120 fps, including the old timing, resting, service and seasoning checks.

| Initial contact for 45 game seconds | Rendered fat | Remaining solid fat |
| --- | ---: | ---: |
| Broad steak face | 3.19g | 31.81g |
| Opposite lean edge | 0.36g | 34.64g |
| Fat-cap edge | 11.82g | 23.18g |

Standard dry sear + butter B: core 58°C in ~156.2s, 12.7g rendered fat. Shallow-oil sear + butter B: core 58°C in ~122.0s, 11.1g rendered fat. Both retain correct crust and serving quantity. A 30s cap-first pre-sear produces ~4.64g before the two broad sears and butter finish; 179.7s to core 58°C, crust .99/.60, total rendered 15.13g, valid quantity.

Checked: total steak+pan lipid and total mass conserved; fat-cap cuts rich in fat, repeated cuts preserve mask/amount; cold/off-pan and full vessel cannot consume solid fat; mixed oil/butter/liquid fat, water phase separation, water-only evaporation, B still requires butter. Old fries/carryover/scoring regressions passed.

## Actual Unity validation

- Unity 6000.3.19f1 isolated Windows Editor, real PlayerLoop: 45-second broad 3.196g, +Z cap edge 11.856g, opposite lean 0.365g. Both solid lipid + pan lipid and entire steak + pan fat conserved within 0.01g; correct rendered-fat phase and support with no collider/mesh bounds drift.
- Actual Z cut after rendering split 18.43g remaining lipid into 1.84g lean and 16.59g cap pieces; original normalized Z subvolumes 0–0.5 and 0.5–1, fat history retained, total mass unchanged. Actual material property blocks tracked the corresponding mask/fraction. Raw, cooked and sliced steak rendered on the actual Unity GPU; non-steak material unchanged.
- Complete actual service and alternate recipe: 31/31 checks passed, no runtime errors. Standard basting served a 337g correct steak plus four golden fries, score 100; intentionally wrong order scored 0, medium-well score 100 (168.5s, core 69.73°C, crust .601/1.028). Enter progression and restart worked; shift average 67.
- Actual cap-first test: 30s cap edge 4.668g, broad sears t95.7/159.1s, active B finish179.5s, core58°C, crust .603/.993, fat15.154g, valid serving quantity and conserved mass.
- Final source candidate a702549: 53/53 focused mixed/cut/capacity GPU checks, zero failures or runtime errors. The last tolerance fix reproduced a mixture at depth .219999984 versus the .219999999 maximum; saturated vessel accepted exactly 0g, no lipid/level change. An actual fat-rich cut remained in full hot cookware for 60s with face 177.41°C; it retained 16.5880623g solid lipid exactly and the pan's 16.5688343g rendered fat did not change.
- Combined actual evidence: 84/84 checks (53 focused on final source, 31 service/alternate recipe on the identical source before the negligible capacity-only tolerance fix). Standalone player build and human playtest for this new feature are not yet performed.
