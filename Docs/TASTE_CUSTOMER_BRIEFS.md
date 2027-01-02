# Optional customer taste briefs (Issue #18, Dot B)

Stacked on exact taste model #20 at `3360550`. This is the customer-side portion of the task. Does not edit ingredients, seasoning, cutting, mixing, vessel transfer, scenes, or current order assets.

### Author an opt-in order
In an `Order` asset, `tasteNeeds` is a list of independent axes with minimum/maximum intensity (0–100) and optional minimum fraction (0–1) of portions satisfying that range. Existing orders without the array keep their exact recipe score and feedback; no provider call or UI change.

Examples:
* Very spicy: ChiliHeat min 65, max 92, optional .65 coverage.
* Sweet and sour: Sweet 45–80 AND Sour 45–80, coverage 0 for each.
* Mild throughout: ChiliHeat 0–15, coverage 1.
* Rich savory: Richness 40–80 AND Umami 40–80.
* Not too salty: Salty 0–65.

The current authored required ingredients/doneness/crust/quantity still apply. For an order explicitly allowing sauce or another optional addition, add the corresponding actual IngredientData asset to `permittedTasteExtras`. Only these additions are exempt from the legacy extra-food penalty, only on taste orders. This is not yet a free-choice mission system. There are deliberately no changed live Order assets pending actual chili/sauce supplies and native validation.

### Integrate the real simulation adapter (Dot A)
The independently compilable customer branch exposes `PlateJudge.CaptureTasteSnapshot` as a delegate with exactly your confirmed API signature. After stacking this branch and the live adapter, register at Unity runtime bootstrap:

```csharp
PlateJudge.CaptureTasteSnapshot = TastePlateSnapshot.Capture;
```

Alternatively use the direct method call in the same evaluator after coordination. Do not construct taste from recipe requirements or desired taste. `Plate.Serve()` already calls `PlateJudge.Evaluate(ActiveOrder, plated)`; this entry point captures the actual plated list once on an opt-in ticket and then evaluates. Without adapter or with no edible snapshot, opt-in orders refuse submission explicitly; legacy tickets still pass through unchanged. No fake flavor. Explicit snapshot overload is for deterministic model/harness tests.

### Evaluation and presentation
A customer must meet every configured axis. The result holds the actual immutable `TasteAssessment`, recipe grade separately, and final score. Taste only reduces, never raises, the conventional recipe grade: rounded recipe score × (0.6 + 0.4 × normalized taste score); any missed target caps the result at 74. Raw/burnt/absent required food (and burnt plated extras) caps at 49. Missing targets, unconfigured orders and unavailable input fail closed without submitting invented measurements. Gold cooking can never excuse an unwanted spicy dish; excellent taste doesn't rescue raw steak.

The front arrival quote and cooking HUD append a compact natural flavor brief; the judged card places actual axis feedback first in its existing scroll area, with the original doneness/crust/seasoning breakdown afterwards. Taste-only typography fitting does not alter legacy requests or layout; `VisibleTasteBrief` aids Unity UI tests.

### Verification
`dotnet run --project Tools/TasteOrderHarness/TasteOrderHarness.csproj`: 128 checks against actual Order, PlateJudge, ServiceSession and linked model, with synthetic taste snapshot (not live Unity), including exact legacy bypass, spicy/mild, sweet AND sour, missing/excess flavor, uneven bites, raw/burnt/missing guard, optional sauce, missing provider and invalid targets, 100 regression cases proving taste never increases recipe score.
`dotnet run --project Tools/CampaignIntegrationHarness/CampaignIntegrationHarness.csproj`: 40/40 legacy campaign checks.
Actual CustomerPresentation C# 9 syntax parsed; actual native UI render/physical serving remains Dot A's test. Native playtest should add at least one spicy and one sweet-sour opt-in ticket after the real ingredient workflow is available, and verify front/compact request, feedback, stable legacy orders and actual physics. No merge to main/shared base without owner approval.
