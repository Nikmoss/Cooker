# Milestone 2 — Service / game loop

Open `Assets/Scenes/Kitchen.unity` and enter Play Mode. No Inspector setup or new packages are required.

## First playable shift

A named customer arrives, an order ticket appears, and cooking is free-form.
Place the requested food physically on the plate and press **Enter** (or numpad Enter) to serve.
The judgement is a snapshot: changing food after submission cannot change its score.
An empty plate is not submitted. Press Enter again to advance to the next customer.
Each new ticket reloads the kitchen with fresh, raw supplies, clean pans and an empty plate; only the shift's scores carry forward.

| Customer | Ticket | In-game cooking target |
| --- | --- | --- |
| Alex | Medium-rare steak and seasoned fries | Steak 58–68°C, both main faces 0.6–1.3 crust; fries 88–100°C, 0.5–1.3 crust |
| Maya | Seasoned crispy fries only | Fries 88–100°C, 0.5–1.3 crust |
| Theo | Medium-well steak only | Steak 68–76°C, both main faces 0.6–1.3 crust |

The temperatures are existing or newly tuned **gameplay** thresholds, not food safety instructions. The first ticket retains the Milestone 1 recipe thresholds.

Minimum quantities are 280g steak and 80g potatoes; steak needs salt 2–5 and pepper 1.5–3 on each main face. Fries need 0.5–1.5 of each seasoning per piece. The ticket intentionally describes the meal, rather than exposing exact numerical scoring targets. The debug overlay is available with **F1**.
Follow the existing simulation controls (see [Milestone 1](MILESTONE_1_SIMULATION.md)).
After three submissions, Enter reveals the shift score, and Enter again starts a new shift.
**Backspace** abandons the current shift and resets all three tickets.

## Judgement model

Each requested ingredient receives a score out of 100: quantity 20, core doneness 35, crust 25, seasonings 20.
Partial servings cap obtainable points in proportion to the amount served.
Doneness, crust and seasoning are evaluated by individual piece and weighted by mass.
This prevents a single correctly cooked tiny piece or unevenly seasoned fries from hiding poorer results.
A completely missing ingredient earns zero. Extra ingredients deduct up to 20 points.
The final meal score averages the requested ingredients; the shift score averages the three meal scores.
Food must be physically supported by the plate (including stacks), not merely hovering above it or being held.

## Scope

This is a prototype service loop, not the finished restaurant UI or campaign. Customers are named ticket cards rather than 3D characters. There is no patience timer, money, or narrative branching yet, so the first playtest focuses on cooking skill and clear feedback.

## Tests

- Deterministic harness: 162 checks, covering Milestone 1 thermal/interaction regressions at 30/60/120 fps, 20 new scoring/shift checks, combined steak-and-fries timing, and medium-well cooking viability. Shallow-oil sear followed by active butter basting reached a 68°C core at 132.7s with crusts 0.60 and 0.93; rested core 68.8°C after 10s. Concurrent 16-piece fries and steak reached a perfect meal score at 125.6s (steak core 60.6°C, fries 92.7°C), in a deterministic fixture with direct seasoning doses.
- Unity 6000.3.19f1, isolated Windows Editor Play Mode: actual skillet sear / butter baste and four Cutter-derived fries, physically plated through GrabController's Rest placement. The first ticket scored 100/100 (steak 158.8s, core 59.07°C, crust 0.603/1.017; fries 49.4s, core 88.03°C, crust 0.682). Seasoning doses were staged for reproducible scoring; actual shaker input was verified in Milestone 1.
- Fries-only negative test: raw 25g potato and unrequested 350g steak correctly scored 0, with portion, core, crust, seasoning and extra-food feedback.
- Medium-well ticket: actual sear and active butter baste reached core 69.53°C, crust 0.603/1.027 at 170.2s; plated core 69.86°C, score 100/100.
- Real Enter input rejected an empty plate, submitted cooked food, held input did not skip judgement, and score stayed unchanged after submission. Next tickets restored the station while retaining results; the shift summary averaged 100/0/100 to 67 and a new shift reset everything. F1 toggled the food diagnostic HUD in both directions. These tests use scripted keyboard input, not a human mouse playtest.
- Final source candidate: 8/8 focused scene/input checks passed on actual Unity with no runtime or compilation errors in the full log. Confirmed initial Arriving phase, next arrival, Backspace resets on a rising edge, held Backspace does not continuously reload, release/repress starts another clean shift, and simultaneous Enter+Backspace prioritizes restart. Cutter now safely handles startup when there is no keyboard device.
- Actual player build and visual layout at multiple resolutions were not tested. Human mouse interaction remains the next manual playtest.
