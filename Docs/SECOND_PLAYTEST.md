# Second owner playtest: improved preparation and physical plating (#29)

Runtime candidate: `2e227a158f5fb9bdba396034f170a46d9d1f975b`, tree `419c8fb95ca4ef57fa41adc812511c6bc9aa4793` (base `76fda9a`). The branch remains a draft PR targeting the prior playtest hotfix, not main.

## Controls
- Hold salt, pepper or chili shaker: **1** Fine (0.5x), **2** Normal (1x, original default), **3** Coarse (6x). Hold SPACE to apply; the held readout shows nominal rate, actual accepted grams and finite stock.
- Whole egg: crack with X, or Ctrl+X for yolk-only mayonnaise. About 6g lemon and 60g oil for one game egg; whisk and incorporate the oil gradually. Whole egg is a lighter emulsion.
- Plating spoon: LMB grab, hold G over the bowl or existing sauce, tap SPACE above the plate. Hold M over a sufficiently thick plated sauce and drag then release M to make a swipe. Q/E sets the direction when tapping M. P still portions; a clear plate uses the sauce profile. Thin liquids stay shallow and can be collected/repositioned.
- Fryer basket: drop cut fries into the real docked basket, K heats; click the dark handle to lift after cooking, aim over the plate and tap SPACE to tip. LMB over the fryer center to re-dock. Previous direct fryer and ordinary food pickup/drop remain available. Ingredient colliders, thermal and mass history are genuine.

## Actual Unity verification (Windows, 6000.3.19f1)
- Baseline owner reproduction: 1.0048g salt took 12.52s, stock debit 1.005g. 16 actual thin fries dropped onto plate and all 16 stood upright; rotational constraint was the cause. Actual yolk mayonnaise took proper ingredient transfers/whisking but was rendered as a generic flat oval. Whole egg remained unmixed at the same oil/acid load.
- Corrected salt accepted 0.40, 0.80 and 4.80g in 10s for fine, normal and coarse. The actual held-only controls, finite stock, full rejection and changing during a food seasoning hold passed.
- Native yolk mayonnaise (85.36g) and whole-egg mayonnaise (121.36g) using 6.08g acid, 60.48g oil and 0.8g salt both finished with emulsion 1, loose fat 0. Actual 20g spoon G/SPACE and M drag changed the existing serving mesh without changing physical mass or taste; reclaim conserved mass.
- Normal direct 16-piece fry drop: 16/16 plated, zero upright. Basket 4-piece actual loading and cooking/tipping settled 4/4 (100g), one upright; actual 16-piece basket cooked in 27.6s, lifted all, had no fryer heat contact while held, off-center tip and re-dock succeeded, all 16 scored as physically plated (100g exact), zero upright. Outside SPACE retained contents, repeat did not duplicate the fries. Salt .2432g and oil 11.19983g through the empty wire basket reached the fryer.
- 184/184 focused actual native checks, 153/153 full demo, 104/104 Taste Challenge and 27/27 legacy service = **468/468** actual native checks, zero runtime errors/warnings. All three demo and both Taste Challenge orders 100/100. Legacy expected 100/0/100, average 67 and clean reset.
- Final 18/18 graphical standalone checks at 1280x720, with stage0/1 no active basket/spoon/scoop/fryer and mixing stage exactly one basket plus scoop and spoon. Mode HUD and spoon coaching rendered legible without overlap. UI fixture staged data for graphical presentation; actual cooking and mass transfers are covered separately above. Total **486/486** actual Unity checks, zero runtime errors/warnings.
- 27,046 separately executed pure assertions passed across seasoning, mixing, vessel, drop, demo progression, taste ledger, taste, taste orders, thermal, breading, eggs, pan seasoning visual policy, and campaign integration. The thermal fixture's presentation-only basket installation stub intentionally does not simulate native basket physics; those are covered by the native tests above.

No human-playtest claim: styling feel and novice ease still need feedback. The previous known-good branch is unchanged.
