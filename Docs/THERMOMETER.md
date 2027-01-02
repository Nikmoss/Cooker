# Physical temperature probe

The dark-teal digital thermometer is always available on the original
counter, near the plate and oil bottle. It is an actual grabbable tool with
an orange control, live three-digit display and stainless probe, not a debug
inventory menu.

1. Click LMB on the thermometer to pick it up.
2. Hover it over food, a pan or the open contents of a vessel. The probe
   descends to the actual reached surface; readings refresh continuously.
3. Scroll to adjust the existing held height if the probe cannot reach or
   the handle is too low above a deep liquid surface.
4. LMB returns the tool to a supported surface.

The focused readout distinguishes current food core, actual contacted face
temperature and historical maximum core (doneness). Egg core refers to yolk;
the contacted surface is white. Plated or cut compositional food keeps its
own current core/face state. A pan reports the actual local compositional
region or native phase touched, plus cookware body temperature and any
local native water/fat temperatures. It does not report a hot pan body as
the temperature of recently added cold oil or water. A bowl, spoon/scoop,
egg bowl, bottle, ingredient jar or breading tray reports the actual contents
batch temperature; aim at the opening. Empty vessels, unheated utensil
bodies, counters and other unsupported objects show no modeled temperature
instead of fabricated ambient data. A mixture's shared bulk temperature is
not an independently modeled water/fat phase.

The tool neither transfers mass nor adds heat. A nearest unobstructed
downward ray owns the measurement. Visual art and probe have no additional
physical colliders. There is one tool per active kitchen, including the
first demo counter; existing locked-stage gating remains unchanged.

The independent ThermometerHarness tests presentation, missing values, live
versus historical labels and the digital display. Actual Unity interaction,
local phase measurement, contact geometry and screen presentation need the
integrated native validation against the companion liquid thermal state.
