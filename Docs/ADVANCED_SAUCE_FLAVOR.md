# Advanced sauces: actual aroma, fond and reduction

Free Cooking now supplies a single finite **Savory stock** jar on the right produce counter. Its `LiquidBlendProfile` asset contains 260g at 20°C: 92% real water, 8% real reusable soluble solids, and authored retained taste coefficients. A new blend can be authored through **Cooking > Liquid Blend Profile** with a stable source ID, constituent fractions, temperature, finite grams, pour rate, and flavor coefficients, then added to the same Free Cooking catalog's `blends` entries. The old ingredient IDs, existing recipes and Demo supply gates are unchanged.

## Playable workflow

1. Heat a real skillet and add oil or butter. Put garlic/herbs into the genuinely hot reachable liquid and sauté. Their finite actual flavor basis is transferred into the carrier; the source itself retains less. A dry/cold/blocked location cannot invent infused flavor. The optional flavor-source labels show real retained load, not additional food grams.
2. Sear steak. Melt butter and hold **B** while the steak is actually in the skillet with hot basting fat. Some already-infused carrier flavor transfers to the exposed steak face; it is debited from the pan rather than duplicated. F1 food readings show the retained sources if present. Cut pieces inherit actual exposed-face flavor according to the existing cut planes.
3. Remove the steak. Actual new dry/shallow browned contact can have transferred some generated browning load into localized fond residue. Pour the finite stock with **SPACE** over that actual residue, heat and **M** stir. Real aqueous contact dissolves the available nearby fond into the stock. No added mass is created by dissolved flavor; dark fond marks reflect the retained residue rather than a spawned food object.
4. Reduce the liquid. Actual latent energy and water evaporation reduce grams while the soluble solid mass and retained flavor stay. The pan reads actual mass, temperature and soluble concentration; the layer becomes deeper-colored, more viscous and concentrated. A useful reduction of 100g stock is around 35–45g with its original ~8g soluble solids. Do not rely on a fixed timer: much depends on actual heat, quantity and contact. Prolonged high heat after strong concentration can scorch and add real bitterness. Stir or lower heat as appropriate.
5. Hold **G** above the actual reachable sauce with the plating spoon or scoop. **SPACE** over the plate serves a real measured portion; optional **M** sweep styles thicker sauce. Returning the actual contents to another vessel preserves flavor, composition and temperature. Tasting/score/evaluation reads only physically served edible mass and retained extensive flavor, with no synthetic flavor points/grams.

`FlavorLedger` stores source-attributed extensive TasteLoad and source-equivalent provenance basis, not edible grams. Every accepted fractional transfer uses independent proportional preview and matching source debit, including native phase collection, bowl/cup transfers, returning composite portions, real coatings and plate sauce retrieval. Aroma/fond can concentrate on water loss; empty carrier residue remains available for actual deglazing. Flavor-bearing egg/breading transfers retain the generalized mixture path rather than silently dropping their extra ledger when converted into a legacy native wash/omelette. Ordinary unflavored recipes retain their previous path and scores. The new fond generation is enabled in Free Cooking, not retroactively required by legacy tickets.

## Validation

`dotnet run --project Tools/SauceLedgerHarness/SauceLedgerHarness.csproj` links actual production flavor, batch, taste, historical fond and visual-state policy source. It checks stable source IDs, 200 multi-source split/recombine cases, rejected/full transfers, real carrier mass and exact retained taste, neutral dilution, finite stock, actual accepted water reduction with solids conservation, concentration and viscosity, sauce transfer, scorch and exact new fond debit/duplicate rejection. This is a deterministic model fixture; actual Unity input/heat/VFX tests are separate.

### Sauce visual follow-up

Reduction art follows the same conserved batch, with a mostly flat multi-ring
viscous surface and a separate rounded collar (no raised-center triangle fan).
Stock gloss becomes softer as viscosity increases, then darker and less shiny
above actual browning 1.0; no change to reduction or scorch thresholds. Actual
dissolved fond concentration tints water/sauce warm amber instead of plain-water
blue (including spoon and plated portions); clean water remains unchanged. A
fond-bearing pan with actual rendered beef fat also gets a slightly less reflective,
more transparent fat layer. These are rendering changes only.
