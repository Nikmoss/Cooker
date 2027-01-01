# Cooker thermal regression harness

Run from the repository root with .NET 8 SDK:

```powershell
dotnet run --project Tools/ThermalHarness/Harness.csproj -c Release
```

This compiles the **actual** gameplay Pan, FoodState, CookingRules and ingredient/liquid C# source files from Assets. It substitutes a minimal deterministic geometry/time/input implementation for UnityEngine so it can test the formulas without an Editor. It does NOT run Unity, real Physics, materials, audio, actual input hardware, scenes or player build. Keep Play Mode testing separate.

Default 30, 60 and 120 simulated FPS. A preheated 200°C skillet, the Kitchen steak size 0.25 × 0.08 × 0.15 (350 g), butter cube 0.07 × 0.07 × 0.07 (100 g), ingredient profiles from the current assets, and the Kitchen pan rates are used. If scene/ingredient tuning changes, revise the matching fixture in Program.cs, then re-run. During the steak trial flip at 0.60 crust on each broad face, add butter, hold B, and flip every 10 s during finishing. Positions and contact bounds are idealised; actual Unity playtest can differ.

Assertions:
- Valid medium-rare steak and crust after sear + butter + active B; 120–210 seconds.
- Dry-only is at least 45 seconds slower and pressing B when dry cannot boost cooking.
- Passive butter is slower than active B; premature basting fails the desired core/crust combination.
- Cooling outside the pan and 30/60/120 FPS agreement.
- A 2.5 × 2.5 × 10 cm cut fry reaches the order in oil; water alone does not brown; boiling then frying also works.
- Actual-cut dimensions from the Kitchen (6×12×6 cm and 3×12×3 cm) heat their cores gradually while retaining a valid golden-crust window.
- Oil accepts melted butter without losing mass; mixed shallow fat can be used for basting.
- Liquid layers, capacity, temperature mixing, evaporation accounting, cold/hot reaction, and three heat levels preserve gameplay invariants.

The harness is outside Assets so it is not included in the Unity player or Editor assemblies.
