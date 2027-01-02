# Campaign spy integration: first real service slice

Issue #5. Stacked on `feature/campaign-spy-prototype` at `77aac20fce3490588fd6ba7eb7576a29722e66a1` (draft PR #4). No merge to main; no changes to prep/mixer/coating, MainMenu, recipe book, input controls, scene/prefab, art or thermal rules.

## What the player sees

Start Campaign normally, cook Alex's existing steak-and-fries order and serve with Enter. The rear-band caption gives a small customer note while the actual ticket stays unchanged. After the accepted plate grade, Enter advances to Maya's existing fries order. If Alex produced actual cooking evidence, a separate owner caption reveals the AI observers and quotes recorded facts from the previous ticket. For example, an undercooked steak and oversalted fries will be named as such; properly browned food can also be observed. The original order, score, food feedback and grade UI remain as before. The caption is informational only: no new keys, modal, clicks, dialogue progression or physics interference. It is not shown on the grade/summary or Free Cooking screen. A short-window fallback caption uses the exact prior fact (prefers a mistake) rather than clipping a long reveal. The full immutable dossier is retained on the session.

Alex (ticket 0) and Maya (ticket 1) are authored observers; Theo and other guests are ordinary. No evidence is invented from aggregate score. Empty plates remain unaccepted; a nonempty plate with only unrequested food may legally earn zero, but produces no named technique evidence or reveal. If the first observer has no evidence, the reveal waits until a later arrival after a real observed ticket. A second observed ticket enables the future cook-off lead. Deliberate misdirection UI, subsequent days, and the duel itself are out of scope.

## Implementation

- `PlateJudge.Evaluate` keeps the original recipe-specific scoring and feedback calculations. It collects immutable typed evidence from the exact per-piece doneness history, crust/burnt predicates, and requested Salt asset's existing per-face or summed doses. Positive claims require all present pieces to meet that criterion; mistakes require an actual failing piece or face. No wrong inference from pepper, aggregate score or text parsing. The two authored fries dishes display potato evidence as `fries`; other named ingredients use their data labels. Mistakes are ordered before positives for the short reveal. No unknown/unsupported technique facts are invented. Dark-but-not-burnt crust is not mislabelled burnt. Quantity, extra ingredients, scoring and feedback are not modified.
- `PlateResult.Evidence` is a read-only snapshot. `ServiceSession` optionally owns the existing `SpyCampaign` instance and matching arrival; `Plate` opts in only when building a real campaign service. Record only on accepted submit and only the authored observer's facts enter the dossier; ordinary scores still advance service. Any incoming intent is explicitly normalized to `Unspecified`. `Advance` clears the arrival; the existing `Plate.pendingNext` carries the same session through scene reload. Fresh start, Backspace, finished shift restart and menu exit discard continuation; Free Cooking returns before service creation. The model stays scene-independent. The default ServiceSession constructor retains the noncampaign path for existing harnesses.
- `CustomerPresentation` reads the immutable arrival without mutating state in OnGUI. Caption reserves existing native pan HUD space, avoids the guest/order bubble, and falls back to bottom-left away from the Main Menu button on short windows. Existing public presentation flags remain; `VisibleCampaignDialogue`, `ShowingCampaignReveal`, and `CampaignDialogueRect` support native review. No UI input handling changed.

## Independent validation

From the repo with .NET 8 (only the existing deterministic Unity stubs are used, not a Unity runtime):

```sh
dotnet run --project Tools/CampaignIntegrationHarness/CampaignIntegrationHarness.csproj
dotnet run --project Tools/CampaignHarness/CampaignHarness.csproj
dotnet run --project Tools/ThermalHarness/Harness.csproj
```

The integration harness compiles actual production `PlateJudge`, `ServiceSession`, `SpyCampaign` and food model files with the existing thermal fixture stubs. It checks full exact feedback strings for perfect and erroneous plated recipes, typed positive/negative evidence, ingredient distinctions, per-face salt, ordinary and empty/unrequested guests, duplicate submission, carried-session reload identity, reveal accuracy, forgotten intent, normal scores and fresh session reset. UI/scene lifecycle is source-reviewed, not executed by those stubs.

Results on .NET SDK 8.0.428, directly compiling the project sources via Roslyn C# 9 and executing them under .NET 8 (normal CLI first-run NuGet mutex unavailable in the sandbox): **40/40 integration checks, 45/45 model checks and 360/360 existing full thermal/service checks passed**. An additional temporary deterministic differential harness compiled the pinned legacy evaluator beside the new evaluator; **200/200** seeded mixed/empty/extra-food fixtures matched score, feedback, dish, HasFood and reaction exactly. Roslyn C# 9 syntax parsing of all five changed/new C# sources found zero syntax errors. This was an independent cloud run, not Unity validation.

## Native Unity checklist for integration owner

Use Unity 6000.3.19f1 on the exact draft-PR head before integrating with prep work. Start from MainMenu -> Campaign; direct Kitchen should also start a fresh service.

1. During Alex's arrival/cooking, verify the caption and normal order remain readable (1280x720, 1920x1080 and 1024x768); no pan status, guest bubble or controls obstructed. Serve real undercooked steak and oversalted fries (the original score/feedback must agree with the baseline); assert `Plate.Session.Campaign.Observations` contains Undercooked steak/Oversalted fries and Unspecified intent. Score/grade still display actual `PlateResult` unchanged.
2. Press Enter to advance; confirm the same campaign instance is carried after scene reload, `OrderIndex==1`, `CampaignArrival.IsReveal`, and `Plate.Presentation.ShowingCampaignReveal`/`VisibleCampaignDialogue` after OnGUI. The caption should quote exact earlier mistakes including the fries/steak facts if room permits; compact fallback must show a real prior mistake. Actual Maya order still visible. No interaction blocked, no invented text. Confirm no duplicate records after repeated Enter/carry.
3. Serve Maya; verify second observation and `CookOffReady`/conventional lead. Continue to ordinary Theo; scores preserved, no spy observations from him, no repeat reveal. Finish shift; next Enter starts fresh. Backspace mid-run also clears run, not just food. ESC -> Main Menu -> Free Cooking has `Plate.Session == null`, no narrative caption, no service. Return to Campaign and confirm fresh initial dialogue/history.
4. Negative path: empty Enter must not submit or observe; extra-only accepted plate has empty evidence and Maya arrival does not invent a reveal. Verify 0/100 scoring behavior/feedback and no state in Free Cooking. Test repeated Backspace/Enter and native input on both modes.
5. Native compile, Play Mode, visual legibility, actual input, scene reload, errors/warnings and full existing service regression still require Unity. Record exact head, counts and logs; no native results are claimed by this PR.
