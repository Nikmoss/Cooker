# Adjustable shaker flow

While holding the real Salt, Pepper or Chili shaker, press **1** (Fine),
**2** (Normal), or **3** (Coarse/bulk); top-row and numeric keypad both work.
Hold **SPACE** to shake as before. Number keys affect only the currently
held shaker; other tools and cursor/height controls remain unchanged.
Each shaker remembers its own selection until its supply is reset.
All start at Normal, the exact old calibration.

| Mode | Dose multiplier | Salt/Pepper nominal g/s | Chili nominal g/s |
| --- | ---: | ---: | ---: |
| Fine | .5x | .04 | .08 |
| Normal (default) | 1x | .08 | .16 |
| Coarse/bulk | 6x | .48 | .96 |

These are game tuning rates before ray misses and existing direct-food
face area compensation. Real accepted mass is clipped by finite stock,
actual surface hit and vessel capacity; rejected pours debit zero. The
held-shaker panel labels the selected flow, remaining stock, nominal
rate, and the actual total grams delivered during the current/last
shake. The visible spray gets lighter/heavier and loop pitch changes
slightly; Normal is identical to the earlier visual/audio settings.
The same physical pulse frequency and ray paths remain in every mode;
neither an extra ingredient nor a separate flavor ledger is created.
