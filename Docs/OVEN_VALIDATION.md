# Combined ingredients, aromatic sauces and oven: validation

Runtime candidate: `85254ea8c7e5e8d8f1754ebcdfe9933cc0101ef3` (tree `50bfb5bf84b901ed4621cb5630047f63a75974b0`). This contains the ingredient catalog and aromatic sauce milestones plus actual oven cooking. No main merge.

## Native oven

Unity 6000.3.19f1, separate isolated project, actual mouse/keyboard input. Exact final oven replay **242/242 checks**, no runtime errors/warnings. Actual power and door shortcuts (including held keys) act once; real rack moves original supported food, rejects obstructed/oversized/moving loads, excludes hidden/closed transfer targets, and keeps other cooking unchanged. Thermometer reports separate actual air, metal, food and local contents. G/SPACE/P carry real mass; no phantom ingredient.

Representative native gameplay (simulation seconds, not real kitchen timing):

- Preheat 180°C mode: approximately 40s to air 178°C, tray ~160°C; opening loses air heat while retaining hotter rack.
- 220g chicken at 180: about 49s, core 74°C, browned crust, 206.9g retained; plated normally.
- Reverse sear: 100°C oven pull at core 38°C, then real skillet sear to both sides ~.60 crust; plate core 60.93°C.
- Four actual cut and Shift-gathered potato pieces (25g each): 56.4s at 180, core ~88.1°C, each ~17.3g retained. Smaller produce can overbrown faster: stagger loading or remove pieces separately.
- Actual bowl flour/water kneaded and P-portioned 70g dough: 77.8s at 180 to core 96.36°C, bake setting .8009, 52.803g retained +17.197g water loss, expansion ~1.20, brown .342 and no burn. Further 220 heat for ~35.5s produces visibly burnt dough; it remains structurally set and can be handled but burn affects its quality.
- Direct tray dough lifted as a real 70g portion: remaining tray mass plus portion plus measured simultaneous evaporation balances within .001g. Real separate-white meringue at 100 set in ~111s, with 8.02g evaporation and no burn. Custard at 100 set in ~76s, core 78.19°C, no damage. Whole shell egg at 140 peels after ~45s; intact 60g until real peel.
- Bread/dessert shapes are functional stylized placeholders; future dedicated mesh/material art can improve visual fidelity without changing simulation.

## Player and performance

Two real independent D3D11 cold starts (1080p and 720p), full original/produce/oven worktops visible on first Free Cooking load; resize both directions preserves all bounds. A prior test caught a real initial 1080 camera crop that healed after resize. Corrected camera frames transformed collider corners after actual viewport initialization; legacy modes remain unchanged.

Final 1080p same-system matched benchmark (median / 1% low FPS): idle 220.18 / 139.00; two-burner active 162.22 / 81.46; actual sauce load 216.06 / 114.33; loaded oven 217.34 / 173.49, GPU median 4.435–4.505ms. Previous phase2 214.05 / 197.08 idle/active medians; wider final camera shows more objects, and active median is lower in this one run while low percentile remains essentially unchanged. No general optimization claim.

Clean nondevelopment Windows x64 Unity build: 125,736,713 report bytes, 17.76s, no build errors/warnings. PE machine 0x8664, no test runtime injected. Real D3D11 standalone smoke remained alive for 14s, no logged exception/shader/error/crash. Verified ZIP 185 entries / 51,193,202 bytes, SHA-256 `25B47880E70B51C4489B01DDED6442C9EACE704F91778C5CE650660840C60BB0`.

## Deterministic validation

34,510 passing assertions in combined model/geometry/asset harnesses: authored assets 91, oven appliance 132, thermometer 29, legacy thermal 429, egg 89, sauce ledger 237, mixing 66, vessel 3621, taste ledger 6055, taste 1505, taste order 138, bowl surface 5966, breading 166, pan seasoning visual 36, seasoning flow 57, demo 15398, campaign integration 40, food drop 47, oven food 105, sauce pan 110, ingredient profile 96, ingredient assets 20, liquid thermal 63, native scoop model 14. Runtime camera-only follow-up does not alter these harnessed policies.

## Exact final native regression result

**1,215/1,215 actual Unity checks, zero failures/runtime errors/warnings**, all re-run after the final camera fix: oven 242, aromatic sauce 161, Demo 258, Taste 104, legacy Campaign 27, data profiles 370, profile art 53. Grades retained: Demo 100/100/100, Taste 100/100, Campaign 100/0/100. The production build corresponds to this exact runtime tree; this validation document is the only subsequent branch change.
