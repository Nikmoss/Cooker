# Cooker — Prototype playtest

This is an isolated playtest branch, not the finished campaign. The integration branch remains a stable snapshot of the cooking simulation, art, three-order service loop and controls.

## Play it

In Unity, open Kitchen and enter Play Mode. For the Windows player build, **extract the complete ZIP first** into a normal folder. Double-click `Cooker.exe` (or the executable named Cooker Playtest). Keep the executable, `*_Data` folder, UnityPlayer DLL, and Mono/runtime files together. Do not run only the executable from inside the ZIP. No Unity installation is required to run the Windows player.

The first customer orders a steak and fries. The new **Kitchen Coach** displays the current hint and cooking readings. It observes actual player actions, so the tips progress when the player accomplishes them. Cooking and serving are never locked by the tutorial. The second and third customers use the existing independent service loop.

| Input | Action |
| --- | --- |
| Left click / mouse | Pick up, move, drop at the teal footprint |
| Shift + left click | Gather nearby pieces of the same ingredient |
| Hold RMB + mouse | Rotate one held item freely; RMB click rotates a held group |
| Q / E, F, wheel | 90° turn, 180° single-item flip, lift height |
| C / R | Cut at the green preview, switch cut direction |
| Hold Ctrl | Disable midpoint snapping for free cuts |
| H / J / K | Toggle right skillet, left pot, back fryer |
| Shift + H/J/K | Cycle heat intensity |
| Space | Season or pour when holding the corresponding container |
| B | Baste with butter in a shallow pan |
| Enter | Serve plate / confirm feedback and next customer |
| T / N / P | Hide or show coach / next tip / previous tip for review |
| F1 | Detailed simulation readouts (initially hidden) |
| Backspace | Restart shift |
| Esc | Release mouse cursor (does not pause cooking); click to recapture |
| Alt+F4 | Close Windows player |

The coach guides pickup, seasoning, first and second sear, butter basting/resting, potato cutting, deep frying, and serving. Its target temperatures are **gameplay simulation values**, not cooking or food safety advice.

## A quick first playtest (10–15 minutes)

Give testers the ZIP and only the extraction/launch instructions initially. Let them use the in-game coach without coaching them yourself. Ask them to serve all three guests once, even if a dish goes wrong. The point is to learn whether the controls and cooking are understandable and enjoyable, not whether they get a perfect score.

Ask five concrete questions afterward:

1. Did you know how to pick up, flip, cut and drop food without being told?
2. Did you understand when the steak or fries were ready? What visual clue did you use?
3. Which action was frustrating or unclear? Was the difficulty cooking skill, or fighting the controls?
4. Which part felt satisfying? Did you want to make a second attempt?
5. What score did you receive for each guest? If something broke, send the screen recording or screenshot and the sequence of actions.

Record the tester's total approximate play time and the first place they became stuck. Do not tell them how to score 100 before their first try. Fix repeated usability problems before adding more recipes or narrative.

## Validation

- 221/221 deterministic harness checks passed, including 20 coach progression/skip/review tests, plus prior thermal, carryover and scoring checks.
- Final source candidate `33fa46b4d3447808f34115d68bddbd025875b35c`: actual Unity 6000.3.19f1 Play Mode **152/152 assertions passed, no runtime errors**. Real synthetic mouse/keyboard input exercised all eight tips, salt and pepper on both steak faces, skillet sear and flip, active butter baste, carryover rest, actual C/R potato cutting, group pickup, frying and seasoning. First real meal scored 100/100, with actual seasoning rather than staged doses.
- T hide/show, P previous/review, N resume/skip, F1 diagnostic toggle, early raw-food service (score 10, coach exits without blocking), next customer (score retained, no coach), and Backspace (new first-ticket coach) passed.
- Actual BuildPipeline nondevelopment **Windows x64 Mono** build succeeded in 2:17, BuildReport 112,197,024 bytes, zero errors and zero warnings. Cooker.exe was verified PE x64; UnityPlayer, Data and Mono dependencies present. Production assembly included the coach and gameplay code and none of the isolated test-driver classes.
- Actual standalone Cooker.exe smoke launch (D3D11, GTX 1650) ran for 10 seconds, initialized Unity/input/Mono/PhysX without exceptions, and exited after the launched process was stopped. Full tutorial gameplay was validated through the Unity Editor PlayerLoop, not manually inside the packaged executable. Human playtest and visual review on a second PC remain pending.
