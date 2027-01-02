# Taste simulation contract (Issue #18, phase B)

**Status:** isolated deterministic model and real MixBatch adapter. Nothing here changes the scene, current orders, current player inputs, cooking, mixer or physics. This is not yet a playable taste system. Dot A owns the live integration and native Unity verification; use a new candidate branch. This PR starts from native-tested #16 at `53eaef07`, not the moving visual branch.

## How it works

The seven independent axes are sweetness, sourness, saltiness, bitterness, umami, chili heat, and richness. Heat does NOT mean temperature; black pepper is intentionally not counted as chili. Scores are gameplay calibration, not a nutritional/chemical model. Sweet and sour can be simultaneously high. No cancellation or single generic "deliciousness" scalar.

A `TasteLoad` contains additive nonnegative flavor units, with one unit per gram yielding intensity 50. A cooked edible `TastePortion` consists of grams and its total load; `Intensity = 100 * load / (grams + load)`. Zero loading gives zero intensity, higher concentrations approach 100. Combine portions by adding load and mass before calculating intensity. A homogeneous fraction preserves intensity. A massless flavor load is invalid.

`TasteMix.Snapshot(batch)` reads all actual ingredient grams from the existing transfer ledger, not the recognized recipe or label. Its per-gram basis is editable via a coefficient callback. Example calibration: 8g sugar per 100g gives sweet 50; 12g acid (lemon juice) gives sour ~50; 1g salt gives salty 50; 0.3g game chili powder per 100g gives chili heat ~49. These are tuning examples, not quantities to use in real-world cooking. `TasteMix.ChiliPerGram` is a proposed 320 coefficient; actual chili must be added by Dot A to an accessible, physical supply/dose ledger. `TasteLoad.Cooking` adds savory depth from normalized browning and bitterness from burn history. It does not award chili heat based on cooking temperature.

### Live snapshot rules (Dot A)
- Add authored base ingredient flavor coefficients per gram (including naturally sweet onion/carrot, umami meat, fatty richness). Do not use appearance, string names, or recipe recognition as authoritative flavor. Avoid double-counting material already represented by a cooked mixture's source ledger.
- For a real food object, snapshot its current edible grams times base coefficients + retained face seasoning loads + retained coating loads, plus actual cooking history. In the present code, direct shaker dosage is not in grams; calibrate explicit per-dose coefficients and conserve accumulated load on cuts, using the existing cut logic or a separate extensive ledger. If seasoning is mirrored from coating into the legacy `FoodState.seasonings` list, count either the exact coating grams or the mirror, **not both**. Never add coating grams to total mass if already included in the food's amount.
- Read a cooked mix / sauce from its owned `MixBatch` continuously or preserve its exact snapshot when converted into a `FoodState`. Do not replace it with a generic sauce asset's default flavor. Exclude shell waste, pan contents not served, and inedible objects. No free flavor from previewing, failed pours or repeated evaluations. Use actual retained water/evaporation and accepted transfer amounts, not requested volume.
- `MixIngredient` additions (e.g. chili) must append after Pepper, update the existing fixed array and all enumeration/mass/color/supply/cooking paths. Use `TasteMix.ChiliPerGram` through the coefficient callback or extend the switch in the integration branch. Ensure chili, sugar and acid are accessible from the player controls and distinct from black pepper. `TasteMix.PerGram` intentionally fails closed if an unhandled nonzero new ingredient appears; explicitly author every new coefficient.
- On actual mixed bites, combine base food and clinging coating into one portion; separate physically served sides stay separate. Per-face hotspot detail is possible by allocating mass and load per representative bite without duplicating grams. Aggregate tasting uses the complete plate, distribution evidence identifies uneven dosing.
- Proposed calibration for a first authored pass: steak/chicken/salmon umami and richness; potato mild sweetness; carrot/onion stronger natural sweetness; then tune with real cooked plates. Do not silently substitute caramelized color for sweetness or heat for chili.

### Customer requests (Dot B after integration contract)
Provide any number of distinct `TasteTarget` axes with min/max intensity (0–100), plus optional minimum fraction of edible mass individually in the target range. Unspecified axes do not score; an empty plate never passes. Sample briefs:
- "Make it really spicy" = ChiliHeat 65–92; optional coverage .65 for consistent heat.
- "Sweet and sour" = Sweet 45–80 AND Sour 45–80; independent axes, both required.
- "Mild, not spicy" = ChiliHeat 0–15, coverage 1.
- "Rich and savory" = Richness 40–80, Umami 40–80.
- "Not too salty" = Salty 0–65.

`TasteModel.Assess(portions, targets)` returns plate profile, individual axis intensity, in-range mass fraction, min/max measured portion intensity, pass/miss and continuous score. Plate-level score and optional distribution gate are independent; using coverage on every brief is not necessary (a separately served sauce can complement food). Use `Passed` for explicitly required taste ranges, not just a mean score that can hide an unmet axis. `Describe` gives short English diagnostic feedback. UI can localize: "not spicy enough", "too spicy", "not enough acidity", "uneven across the plate". Keep exact legacy `PlateJudge` score when `Applicable == false`; an opt-in order with taste targets can combine taste with existing quantity, cooking and safety checks, not override those checks. Open briefs can allow multiple ingredient choices later, without rewriting the simulation.

## Reproducible tests
Run `dotnet run --project Tools/TasteHarness/TasteHarness.csproj`. In the cloud, direct .NET 8 Roslyn compile of the actual linked source files and runtime execution passed **1487/1487** checks: sweet/sour, chili vs pepper/serving temperature, mild and excessive heat, dilution, salted/salty, natural richness, burn, uneven bites, legacy/no-food contract, exact bounded transfer and real evaporation, custom coefficients, invalid inputs, and 200 split/recombine cases across all seven axes.

Still require native Unity tests from the real player path after integration:
1. Prepare and serve sweet-sour with actual sugar/lemon, sweet-only/sour-only negative controls.
2. Cook a very spicy meal using actual chili, compare no chili, black pepper, mild and excessive chili. Verify visible player controls.
3. Pour, mix, reduce, coat, cut and plate; inspect retained flavor and consistency; rejected transfers don't alter state.
4. Verify legacy orders score identically and existing prep/mixer/vessel/food physics pass.
5. Verify UI ticket states flavor brief and result explains actual measured misses. No phantom sauce in pan counted.
6. No merge to a shared base/main until approval and independently reported real Unity validation.
