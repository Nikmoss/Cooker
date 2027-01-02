# Campaign customer presentation / prototype day

The existing three-ticket service (Alex, Maya, Theo) now presents the
actual customer rather than only an anonymous order box. This is the first
prototype day, not the future rival AI/recipe-theft campaign storyline.

- Each guest enters above the rear counter on the existing 1.5-second
  arrival, with a large waist-up transparent portrait and speech bubble.
  The speech bubble uses the real order's customerName, dishName and
  request. It remains through cooking, and changes to the customer's
  actual PlateResult.Reaction when the dish is served.
- The waist baseline is the projected rear-counter position
  (world x=1.31, y=.05, z=.824). Portraits preserve aspect ratio and
  occupy the rear visual band rather than blocking skillet/fryer,
  ingredient bench or grab/cut targets. No camera, world collider,
  scene interaction or ingredient recipe changes are made.
- A polished service report shows the real immutable PlateResult score,
  feedback/breakdown and reaction. ENTER advances the existing service,
  resetting the station between customers. The last ENTER shows the
  actual shift results and average; another ENTER starts a fresh shift.
  BACKSPACE resets the existing service. No invented grade, recipe or
  story progress is introduced.
- Customer assets are supplied by the parent at Resources/CookerArt/
  Customers/Alex.png, Maya.png and Theo.png, with transparent backgrounds.
  A procedural full-bust fallback is drawn if a named resource is missing.
- Free Cooking creates no ServiceSession, active order, portrait or score.
  It only shows a small sandbox footer. ESC releases the cursor;
  MAIN MENU appears when unlocked, clears pending continuation and
  calls CookerGameFlow.ReturnToMenu(). Campaign uses the same return
  action. Existing direct Kitchen launches default to campaign mode.
- Menu integration requires one narrow GrabController exclusion:
  when unlocked, a left click on
  CustomerPresentation.HitMainMenuButton(Mouse.current.position.ReadValue())
  must not re-lock the cursor. ESC unlock handling is provided by the
  integrated menu/input change, not by this presentation component.

## Tests

```sh
dotnet run --project Tools/CustomerLayoutHarness/CustomerLayoutHarness.csproj
```

54/54 deterministic layout checks using the current kitchen camera's
rear-edge projection at 1280×720, 1600×900, 1920×1080 and the actual supplied
portrait aspect ratios. Checks include substantial aspect-preserving bust
size, panel/portrait above the reachable counter, clear pan controls and
speech readable beside the guest, held-bottle HUD clearance, and native mouse coordinates for the
Main Menu button. The GUI branch also exposes calculated LastLayout,
ShowingCustomer, VisibleCustomerName and UsingFallbackPortrait
for integrated validation.

Actual GPU checks still needed: rendered transparent portrait for each
customer, layout in both 720p and 1080p, Enter score report and shift results,
menu/free route, ESC/mouse menu button, no input regression or runtime errors.

## Integrated visual and gameplay validation

Actual final source `36d1fcf06688642f1ced29171a2abbb2ab484f38`: 22/22
normal-rendered Unity visual checks with authentic, alpha-trimmed Alex,
Maya and Theo portraits (not fallback), aligned behind rear counter.
1280×720, 1920×1080 and 1024×768 layout checks: speech readable, portrait
not covering reachable cookware, and bottle aiming HUD clear while held.
Actual customer score and feedback panel displayed the real score and
plate evaluation (including a deliberate low-score reaction). 31/31
native virtual input/runtime checks verified actual Enter progression,
menu transitions, free-mode no service/order/score and fresh campaign
after returning from free mode. Separate full three-ticket service
27/27, scores 100/0/100, average67, no runtime errors and all egg supplies
reset. 54/54 deterministic customer layout checks pass.

The human portraits are original temporary game art, one expression per
customer; reaction text and grading are real and vary by result. The
long-term spy/rival campaign, final hand-drawn portraits/voice lines,
extra days and new recipe scoring are future work, not claimed here.
