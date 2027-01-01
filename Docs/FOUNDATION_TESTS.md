# Cooker — Foundation fixes: manual Unity test checklist

Branch: `fix/cooker-foundation`. Base: `51b03d6`. Unity version: **6000.3.19f1**.

## Scope of this branch
- Starts the Windows build from Kitchen, not SampleScene.
- Backspace resets Kitchen.
- Serving checks whether food is physically supported by the plate (including stacks), accounts for mass and out-of-order ingredients, and produces quantity feedback.
- Every piece has exactly one crust classification; seasoning is weighted by grams and evaluated on the corresponding best opposing faces.
- Melting is transactional: solid mass is removed only if the pan accepts it. **For now, a pan supports one liquid type.** Mixing butter into water or oil is intentionally rejected, leaving the solid amount unchanged. A future liquid-mixture feature needs its own design.
- Food outside a pan cools toward ambient temperature; each food receives cooking updates at most once per frame.
- Pan membership and submersion include lower/upper vertical boundaries and circular horizontal checks.
- No campaign/customer-manager, visuals rewrite, performance optimisation, input redesign, or package changes.

The existing steak order now requests at least **280g steak and 80g potato** (80% of initial 350g/100g, provisional balance values). Set min/max in the Order Inspector to tune. Cooling coefficients are adjustable on FoodState (surface 0.05, core 0.025).

## Play Mode checklist
Open the project from this branch in Unity Hub. Let import/compile complete. Open Assets/Scenes/Kitchen.unity. Play, leave Console visible, and record any red errors or warnings without clearing existing logs.

| Test | Procedure | Expected |
|---|---|---|
| Scene | File > Build Profiles > Scene List | Kitchen enabled and first; SampleScene disabled |
| Reset | Cut potato or cook steak, press Backspace | Scene reloads with whole original foods and original pan state |
| Quantity | Cut a small slice off steak, place only that slice on plate, Enter | Steak amount is reported insufficient. Full 350g reports quantity OK |
| Missing / extra | Serve empty plate; then place butter alone on it | Missing steak/potato; butter reported outside order |
| Stacked plate | Place two or more pieces in a stack on plate and press Enter | Supported pieces are counted, but food held above plate is not |
| Crust boundaries | In Play Mode Inspector set both opposite steak browning values to 1.4, serve | Excessive crust category, not missing from counts. Above 1.5 -> burnt |
| Unequal seasoning | Cut steak, heavily season only a very small piece; serve with large unseasoned piece | Tiny piece does not excessively increase whole serving's seasoning average |
| Melt dry pan | Heat initially dry Pan (H), put Butter on it, observe amount and butterAmount in Inspector | Every gram lost from solid increases butterAmount by the same amount; liquid level grows |
| Melt incompatible | Reset; heat Pot (J) or Fryer (K), add Butter | Butter does not lose grams; existing water/oil is preserved |
| Cool outside | Cook steak, transfer to counter, wait 5–10s | Surface temperature moves toward 20°C; core follows more slowly |
| Wet/dry edges | Put food just inside and outside Fryer, lift it; compare heat, bubble VFX and audio | Outside/held food is not heated or counted as submerged |
| Normal meal | Prepare and serve steak & potatoes | Cutting, flipping, shaking, heat, colors, sound and evaluation still function |
| Build | Build the Windows player into a new output directory; launch it | Kitchen appears; controls work; Backspace resets |

If a test fails, please send the exact case, the Console error text and a screenshot or short recording. Do not merge this branch into main until the Play Mode and Windows build checks pass.

## Validation performed outside Unity
All 19 C# files parsed without syntax errors. Scene YAML and component IDs, data GUID references, build scene configuration, order values and package lock consistency were checked. No Unity Editor/Play Mode/Windows player was available in the review environment, so actual compilation, import and runtime behavior are not claimed as passed.

## Return to original version
Switch back to `main` after saving or discarding any uncommitted Unity edits intentionally. The fixes are isolated on their own branch; no changes were made to main.
