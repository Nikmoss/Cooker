# Campaign: AI observers and the cook-off (prototype)

Issue #3. Based on `feature/food-physics` at `071e262512c2d837bc096e972c9240aeecd4d64c`.

## Story direction

The restaurant's owner secretly uses AI customers to learn the player's cooking techniques. Initially they look like ordinary guests and interact through the existing orders. Their observations are about **what actually happened on a plate**, not generic praises or failures based on its score. The owner eventually reveals the program and challenges the player to a cook-off using the lessons the observers collected.

Proposed first two beats, using existing customers and dishes:

1. Alex orders steak and fries as normal. A subtle, optional line: "I'll be watching how you cook this. Every little detail matters." After serving, the hidden observer records specific successes and mistakes, e.g. golden steak crust and oversalted fries. The service report still displays the original score and feedback.
2. Maya arrives for fries. The owner interrupts: "Those customers were my AI observers. They recorded browning the steak to a golden crust (Steak and fries); oversalting the fries (Steak and fries). They'll learn from every plate. Let's see who wins the cook-off." This dialogue is generated from Alex's actual observations. It never references Maya's as-yet-unserved fries. Maya's later result contributes another observation record. Theo and later days can extend the dossier.

The prototype leaves the final cook-off, its opposing chef, portraits, cutscenes, voice and rewards open for later design. It does not call any external AI model. The AI diners in this proof are game characters whose data-driven behaviour is deterministic.

## Model contract

`Assets/Assets/_Game/Scripts/Campaign/SpyCampaign.cs` is an isolated, pure C# model. It has no Unity Engine, scene objects, serialized dependencies, external API or file storage. A campaign instance belongs to a run (not a scene reload). The campaign controller assigns hidden observer roles from authored story data. The prototype model accepts the assignment as a boolean; UI must never expose it before the reveal.

- `BeginTicket(index, customer, dish, isObserver)` returns an immutable arrival snapshot with dialogue, reveal flag and exact evidence references from prior tickets. Indices are zero-based, consecutive and unique across a run. Replaying a matching arrival returns the same instance; identity conflicts or skipping an unserved ticket are rejected. The reveal occurs once, on a later arrival after the first observed evidence. If nothing was observed, it waits rather than inventing a revelation.
- `CompleteTicket(index, score, evidence)` is called after an accepted, nonempty immutable service result. The score is recorded unchanged; a numeric score alone produces no evidence. Each `TechniqueEvidence` explicitly identifies an ingredient, technique outcome and intent. Typed outcomes cover balanced/too much/too little salt, doneness, golden/pale/burned crust. Multiple distinct observations per ingredient are permitted (e.g. fries can be uneven). Identical facts per ticket are deduplicated case-insensitively; conflicting intent is rejected. Non-observers' scores are recorded but are not added to the spy dossier. Repeated serve calls return the original record even if presented with different evidence. Model snapshots do not retain mutable input lists or scene references.
- `Stage`: `Unrevealed` -> `Revealed` -> `CookOffReady` when at least two distinct observed tickets have evidence after a reveal. `Ending`: `Undetermined` until cook-off ready, then `ConventionalCookOff` or `AlternateCandidate`. The latter is a **lead**, not a completed ending. The prototype threshold is two distinct observed tickets with explicitly marked misleading mistakes. Multiple errors in one dish count as one ticket; neither a low score nor recurring mistakes prove intent. A future story mechanic must explicitly capture deliberate intent for each affected observation (e.g. a chosen teaching/misdirection action). Successful techniques cannot be labelled misleading.
- `Observations` is internal campaign knowledge: before reveal, UI should only use the innocuous `CampaignArrival.Dialogue`. `RevealedObservations` is a frozen prior-ticket dossier; dialogue previews its first three facts, and a future journal can list the rest. No result or score is modified by story progression.

## Deterministic scenarios

| Scenario | Inputs, in order | Expected output |
| --- | --- | --- |
| Learn then reveal | Alex (observer), score 73, golden steak crust and oversalted fries; Maya arrives | Unrevealed then Revealed; Maya arrival quotes both exact observations, attributed to Alex's dish. |
| Continue toward challenge | Maya (observer), score 21, undercooked fries | CookOffReady; ConventionalCookOff; three facts across two observed tickets; no fabricated deliberate intent. |
| No evidence | Alex (observer), score 0, no typed evidence; Maya arrives | No observed tickets, no reveal or route; score remains 0. |
| Delayed reveal and alternate lead | Maya (observer), explicitly misleading oversalted and undercooked fries; Theo arrives and reveals; Theo (observer), explicitly misleading overcooked steak | First deliberate ticket counts once; second distinct deliberate ticket makes AlternateCandidate; no final ending is played. |
| Accidental mistakes | Two observer tickets score 0 with typed mistakes and unspecified intent | CookOffReady, ConventionalCookOff, zero misleading tickets. |
| Not a spy | Ordinary guest with mistake evidence, even deliberate | Score recorded; no new spy observations. |
| Reset/reload | Replay same BeginTicket and CompleteTicket; create a new campaign instance | Same immutable snapshots, no duplicate records; new run is clean. |

## Future integration (separate issue; not part of this PR)

Current `ServiceSession.Submit` stores a `PlateResult` with numeric score, dish, free-text feedback and `HasFood`. `PlateJudge.Evaluate` already computes weighted per-piece doneness, crust and seasoning, including salt on relevant faces. `CustomerPresentation.DrawService` reads the accepted result and `Plate` reloads the scene between tickets, preserving the `ServiceSession` object via `pendingNext`. `CookerGameFlow` controls Campaign versus Free Cooking.

Integration proposal:

1. Coordinate typed evidence with the simulation owner. Capture factual ingredient/technique outcomes while `PlateJudge` evaluates the immutable result, using existing recipe-specific criteria, not hardcoded real-world temperatures. For example, specific salt-dose comparisons can emit Oversalted; `core < minCore` can emit Undercooked. Preserve the existing score and feedback. Do not parse localized feedback strings or infer ingredient mistakes from an aggregate score. If the current evaluator cannot establish a fact, omit it. Intent needs its own explicit mechanic; otherwise leave it Unspecified.
2. Put one campaign model in campaign-run ownership above scene lifetime. Start/reset on campaign creation/restart; preserve it on clean-station reload and across a future series of shifts. Free Cooking must not allocate or render it. Assign observer roles deterministically from the campaign script. Call BeginTicket once per global ticket index; call CompleteTicket only after `ServiceSession.Submit` returns true. Dedupe model calls protect against repeated inputs; never advance the narrative per IMGUI render/frame. Preserve the original Enter and Backspace behavior.
3. Present the early line, owner reveal and later challenge teaser through the existing customer presentation, with real service scores/feedback unchanged. Display a full dossier in a later journal if needed. No new interaction or modal should block cooking. At reveal, test that facts exclusively refer to earlier submitted tickets. Introduce a meaningful deliberate-misdirection UI only after the narrative/gameplay design is confirmed.
4. Unity integration acceptance: verify two actual tickets with salt/doneness evidence, scene reload continuation, repeated Enter, fresh campaign and Backspace reset, Free Cooking isolation, normal scoring and menu/cursor flow. Deliberate route requires two deliberately marked observed tickets; test accidental low scores separately. Also check text at 720p and 1080p.

## Tests

Run independently of Unity with .NET 8:

```sh
dotnet run --project Tools/CampaignHarness/CampaignHarness.csproj
```

The harness compiles the actual production model directly (no copied implementation, Unity stubs or external packages). The first PR contains only new campaign files, this document and the independent harness. It does **not** make the campaign playable in Unity yet; existing scene, service, scoring, tutorial and UI files are untouched. Native Unity validation is deferred to integration.

Validation on the cloud Linux environment: **45/45** independent assertions passed using .NET SDK 8.0.428, compiling the two actual source files with Roslyn C# 9 and warnings as errors, then executing the harness on .NET 8. The normal `dotnet run` path hit a sandbox NuGet first-run mutex restriction; direct SDK compilation/execution was used instead. No Unity Editor or scene tests were run.
