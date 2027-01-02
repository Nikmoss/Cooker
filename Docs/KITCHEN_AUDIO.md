# Original kitchen foley

A compact original, deterministic procedural audio pack. All 13 clips are
rendered from noise, resonant transients, damped glugs and mechanical air
textures; no externally sourced recording, music, voice or sample is used.
The existing user/project sizzle, boil, fryer, chop and shaker audio files
and their gameplay owners remain untouched.

## Clips

32 kHz mono 16-bit PCM, 1.6 MB total with stable Unity importer metadata.

- **WaterPour**, **OilPour**: continuous thinner/high-frequency water versus
  softer lower-frequency viscous oil flow; seamless loops.
- **SplashCold**, **SplashHot**: wet splash with distinct hot hiss/crackle.
- **EggCrack**, **EggPeel**: brittle shell opening plus wet drop versus drier
  delicate shell break/peel.
- **Whisk**: irregular wet bowl strokes and small utensil contacts.
- **MixerMotor**: seamless mechanical motor/air noise.
- **Crumbs**, **WetDip**: short dry granular and wet coating contact.
- **RoomTone**: low, seamless ventilation, deliberately no music/voices.
- **WoodClick**, **ServeTap**: muted wood/UI touch and light ceramic contact.

## Runtime integration

KitchenSfx installs once for each Kitchen scene (including direct editor
play or scene reload) and owns a small 8-shot pool; no changes to Pan,
LiquidPourer, EggState, EggBowl, Plate, menu or cooking rules are required.

- Water/oil loop volume depends on actual IsPouring and accepted mass rate.
  It fades rapidly in and gently out and follows the bottle mouth.
- The VFX impact sequence only triggers a sonic accent on onset or stronger
  separated contacts; a 10 Hz visual ripple does not produce 10 splash sounds.
- The egg observer detects Shell→Fried/Poached or Shell→Peeled transitions.
  An accepted egg into EggBowl triggers exactly one crack by its actual
  increase in both edible and discarded shell mass. Existing baseline
  objects, scene resets and the bowl emptying are silent.
- Manual mixing audio follows actual bowl progress, not the M key alone;
  room ventilation fades in quietly. Real Cooking→Judged plays a gentle
  plate contact without altering its actual score.
- Gameplay RNG is not consumed. Loop and one-shot gains are bounded.
  Existing AudioSources remain otherwise unchanged.

### Reusable station API

```cs
AudioClip clip = KitchenSfx.Clip(KitchenSound.MixerMotor);

// Create once on station setup; source is attached to owner lifetime.
AudioSource motor = KitchenSfx.CreateLoop(transform, KitchenSound.MixerMotor);
// Drive each frame only while the motor is actually doing work.
KitchenSfx.DriveLoop(motor, isWorking, .22f);

// The mixer/dredge worker calls only after actual accepted events.
KitchenSfx.PlayAt(KitchenSound.Crumbs, impactPosition, .24f);
KitchenSfx.PlayAt(KitchenSound.WetDip, impactPosition, .24f);
KitchenSfx.PlayAt(KitchenSound.EggCrack, actualPosition, .34f);
// If desired for an existing UI control (not wired into menu by this change):
KitchenSfx.PlayUi(KitchenSound.WoodClick, .18f);
```

If a future station accepts an egg without going through EggBowl's current
mass/events, call PlayAt only after its successful transfer. Do not duplicate
the sounds for the standard EggBowl, Shell→Fried/Poached or peeling paths
already watched. A future stand mixer should drive its own motor loop
through actual mixer state; the manual whisk observer is limited to EggBowl.

## Validation

```sh
python ArtSource/generate_kitchen_sfx.py --verify-only
dotnet run --project Tools/KitchenSfxHarness/KitchenSfxHarness.csproj
```

- 83/83 waveform checks: 13 original clips, PCM16 mono 32 kHz, bounded RMS
  and peak, low DC, all five loop seams within benign sample slope, one-shot
  endpoints at zero, import metadata and distinct water/oil, cold/hot,
  brittle/wet and room-noise spectral characteristics. Repeated generation
  produced byte-identical WAVs and GUID metadata.
- 26/26 deterministic runtime policy tests: accepted vs blocked flow,
  capacity fading, impact debounce/onset, shell mass acceptance, real mixing
  progress, smooth 30/60/120 FPS gain and release.
- Actual Unity audio import/scene, event activation and resource loading
  still need integrated engine validation. This environment did not permit
  subjective audio listening; measurements verify shape/levels and seams,
  not a human listening evaluation. Final mix loudness can be tuned after
  the owner's in-game playtest.

Final integration adds station-specific accepted event hooks: MixBowl successful
egg transfers and manual whisk, StandMixer actual running/docked state,
BreadingTray successful dipped mass (debounced) and actual accepted wash before
sound, plus MixJar successful visible powder or liquid transfers. The SFX sources
are children of the owning objects and stop on scene unload.
