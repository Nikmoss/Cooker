# Main menu and kitchen navigation

`Assets/Scenes/MainMenu.unity` is the first enabled build scene. **Kitchen**
remains enabled second; the old disabled SampleScene is unchanged.

- **Campaign** opens the normal Kitchen service with customer tickets.
- **Free cooking** opens the same station with the session mode flag set.
  The kitchen/service presentation consumes that flag; the menu does not
  duplicate the Kitchen scene or change food/thermal logic.
- **Recipe book** has nine pages covering the three existing scored dishes,
  chicken, salmon and the four broad egg-technique entries. Recipes describe
  tested compressed-game targets and real in-game controls, not real-food
  safety advice. Chicken/salmon/egg pages are practice recipes, not suddenly
  added scoring tickets.
- **Controls** lists handling, cutting, burner levels, seasoning/pouring,
  basting, eggs, serving, restarting and debug controls.
- **Quit** requires a confirmation with "Keep cooking" selected initially.

The menu uses the project's existing lightweight GUI approach, with Input
System mouse-position hit testing and edge-triggered input independent of
legacy IMGUI events. Up/down or Tab cycles keyboard focus, Enter activates,
Esc returns (or opens quit on home). Clicking rows/buttons works directly.
The recipe list also accepts left/right and Home/End. UI scales uniformly
relative to the smaller window dimension, rather than stretching text.

`CookerGameFlow` is a static session mode flag, not a save system:

- `IsFreeCooking` is false when Play starts directly in Kitchen.
- `StartCampaign()` / `StartFreeCooking()` set mode and load Kitchen by name.
- Mode survives existing clean-station Kitchen reloads.
- `ReturnToMenu()` / `EnterMenu()` reset mode; Return loads MainMenu by name.

`Resources/CookerArt/MenuBackdrop` is an optional Texture2D. If absent, the
menu draws its deterministic original amber/charcoal procedural backdrop;
there is no required download, package or image. A scrim preserves text
contrast over supplied art. The title uses an available OS serif font with
the normal GUI font as fallback.

## Validation

- MainMenu scene YAML parsed, root camera and script references checked.
- Enabled scene order checked (MainMenu, Kitchen).
- All three new C# files parsed cleanly by tree-sitter.
- Menu rows and recipe/control page frame fit the full virtual viewport
  at 640x480, 800x600, 1024x768, 1280x720, 1366x768, 1920x1080,
  2560x1440, 3440x1440 and 1280x800.
- Kitchen scene/data/thermal/input/scoring files unchanged by this menu
  addition. Actual Unity compilation, artwork readback, mouse + keyboard
  page navigation, scene transitions, service behavior in both modes and
  standalone build/startup still need integrated GPU playtesting.

## Integrated validation

Exact production source `36d1fcf06688642f1ced29171a2abbb2ab484f38` on
Unity 6000.3.19f1, isolated Windows environment. Built a test-only Windows
x64 standalone player (119,104,980 bytes, zero build warnings/errors).
31/31 native virtual-input/runtime checks passed including MainMenu as
first scene, Home/recipes/controls, quit cancel, actual keyboard/mouse
selection, Campaign, free cooking, Escape release and native Main Menu
click, no re-lock/pickup on menu click, clean mode reload. Separate normal
rendered player confirmed actual IMGUI menu and recipe presentation;
22/22 visual checks passed. User's normal player can start from MainMenu
automatically; in the Unity Editor, open Assets/Scenes/MainMenu.unity to
test frontend, or play Kitchen directly for a fresh Campaign session.
