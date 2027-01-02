# Egg gameplay prototype

This is a new optional ingredient/mechanic, not a change to the original
steak/fries tickets or the sauce branch. Egg gameplay and art are separate
from ordinary meat/starch heat rules. All geometry/textures are original
procedural assets; no external model or image is used.

## Counter integration

The ingredient bench can spawn any number of whole eggs and one mixing bowl
at actual supported **centre** positions:

```cs
EggSupply.Spawn(new Vector3(x, counterTop + EggSupply.WholeSize.y * .5f, z));
EggSupply.SpawnBowl(new Vector3(x, counterTop + EggSupply.BowlSize.y * .5f, z));
```

Whole egg size 5.2 × 7.0 × 5.2 cm. Mixing bowl diameter/width .19 m, height .052 m.
The integrated egg-station branch spawns **four whole eggs** and one bowl
on the actual right-counter support collider (rear x=1.11–1.425 / bowl x=1.68,
z=.60). Resetting the station replenishes the four eggs and empty bowl;
nothing is created out of thin air within one ticket.

## Player controls and forms

- **Boiled:** pick up the intact egg with LMB, drop in water in the pot, turn
  the pot on. White/yolk heat and set independently; hover over the egg to
  see the current cooked state. Lift the egg and press **X** only when the
  white has set to peel. Press **X** again over an empty, stable board or
  plate to make two genuine half-egg portions showing the yolk cross-section.
  A raw whole egg cannot be seasoned or cut. A dry hot shell scorches rather
  than awarding a boiled egg.
- **Sunny-side / over-easy / over-medium / over-hard:** hold a raw shell egg
  over an unobstructed shallow skillet and press **X**. Validated placement
  consumes the shell and creates a spreading white and glossy yolk with a
  consistent physical footprint. White denatures translucent → opaque,
  underside browns if left on high heat. Raw loose egg cannot be picked up.
  When the white has set, pick it up, press **F** to flip, and place it back
  in the skillet; the actual face in contact changes heating and finish.
- **Poached:** hold a raw shell over water at least 3.2 cm deep with little
  fat and press **X**. The white surrounds the yolk, turns opaque as it sets,
  and does not fry while in the clean water. Insufficient shallow water or
  deep oil isn't treated as a shortcut.
- **Beaten / omelette / scrambled:** press **X** while holding raw egg above
  the mixing bowl. The bowl accepts up to three eggs' exact edible mass.
  Pick up the bowl, hold **M** until beaten. Move above an unobstructed
  shallow skillet and press **SPACE** (one discrete pour of the actual
  beaten contents). Leave it to set for an omelette, or put down the bowl and
  hold **M** while pointing at the cooking egg/skillet to stir before the
  mixture sets; it forms soft scrambled curds. Stirring an already-set
  omelette cannot instantly convert it. A full bowl or invalid pan cannot
  consume any mass.

An intact 60 g egg accounts for 36 g white, 18 g yolk and 6 g shell.
Every crack/peel removes exactly 6 g from edible contents while retaining an
explicit discarded-shell quantity associated with the resulting food/bowl.
Bowl transfers preserve constituent mass and temperature, the source empties
only on success, halves conserve both edible and discarded mass. The shell
waste is accounted numerically rather than left as physical debris. Whole
shell and unset egg do not count as edible plated food; edible eggs remain
extra ingredients for existing tickets until deliberate recipe integration.

## Heat and art

An opt-in FoodState flag skips generic Pan cooking/rest rules only for eggs;
the egg resolves actual local water depth, local fat, pan floor/contact,
physical support and side orientation. The shared FoodState amount, core,
surface temperatures and browning remain available to HUD and future recipe
logic. Persistent white and yolk set progress does not reverse on cooling,
and carry-over heat can continue to set the centre after removal.

Compressed gameplay timings at uniform full 100°C water contact from ambient:
soft-boiled around 30–40 s, medium around 50 s, hard around 60–70 s. Less
immersion increases time. Medium skillet sunny-side ~30 s after pan heat is
established; a brief 5 s actual flip gives over-easy, longer flips set the
yolk. Runny poach ~25–30 s at full warm-water contact. These are game tuning
values, not real-food safety recommendations.

Egg visual meshes are independent white/yolk surfaces and dedicated procedural
egg shape, shell pores, shallow spreading disc, poached oval, exposed boiled
centre and clustered scrambled curds. Egg art children have no colliders.
Existing seasoning amount input works on exposed edible egg, but the
organic steak/potato grain projection is not reused for these separate
multi-part meshes. Generic knife cutting is intentionally blocked for eggs;
X provides the original boiled-half interaction.

Deferred: individually separated whites/yolks, actual shell debris/disposal
tool, folded/filled omelettes, sauces, emulsions, custards/baking, egg recipes
and egg-specific score balancing, richer whisk/spatula animation, seasoning
grain projection on custom egg geometry.

## Testing

```sh
dotnet run --project Tools/EggHarness/EggHarness.csproj
```

68/68 deterministic checks for constituent conservation, failed peel, thermal
progression (soft/medium/hard, sunny-side/over-easy/medium/hard, poached,
overheated), 30/60/120 FPS consistency, carry-over, limited water contact,
halves, raw pickup restriction, bowl capacity/mixing/transfer and omelette vs
scrambled timing. Actual Unity validation must exercise the live counter
spawner, keyboard X/M/SPACE/F, placement/heat contact, visual state transitions,
bowl source cleanup and service/reset regression.

## Where the ingredient goes next

The key is a data/state model, not custom one-off recipes for every dish:

| Egg form or technique | Possible gameplay uses | Status |
| --- | --- | --- |
| Intact shell / soft, medium, hard boiled | Breakfast, salads, ramen/topping, sliced/halved garnish | Playable; X peel and halve |
| Raw cracked / sunny side, over-easy, over-medium, over-hard | Breakfast plates, burger/sandwich topping, fried rice | Playable, independent white and yolk heat |
| Poached | Eggs Benedict, toast, warm salads | Playable in deep clean water |
| Whole beaten egg | Mixing base, batters, egg wash, breading, binder (meatballs) | Playable beaten base; combining with other ingredients later |
| Omelette / scrambled curds | Breakfast, filling, folded omelette, frittata | Playable basic set/stir forms; fillings/folding later |
| Separate whites and yolks | Whipped whites/meringue, yolk-rich pasta, mayonnaise/hollandaise, custard | Next extension: separator, conserved component containers, whisk aeration/emulsion heat limits |
| Baked/steamed eggs and egg-based sauces | Custard, quiche, baked eggs, carbonara, custard sauces | Requires oven/steam or sauce/emulsion mechanics |

Difficulty should come from timing, heat level, set/texture feedback and
actual technique, not recipe checkboxes. Keep ingredients and mixing reusable
when sauce and later campaign branches are merged.

## Actual integrated validation

Unity 6000.3.19f1, isolated Windows GPU Play Mode, exact source
`43fd441f77c44392fb4399ea4486b7272936ded8`: **59/59 focused egg checks,
27/27 full-service checks, zero runtime errors/warnings**. Integrated
deterministic harness: 68/68 egg and 360/360 prior thermal/food checks.

- Four intact 60g eggs and one bowl spawn visibly on the supported right
  counter. Invalid/blocked actual held X leaves the shell intact; raw shells
  do not cut, season or score. Valid X cracks the egg and conserves edible
  and shell mass. Actual keyboard F flip changes the heated face.
- Sunny-side reached white set .881 in 29.3s with runny yolk. Actual 5s
  flip reached over-easy yolk set .106; prolonged flip reached .860
  (over-hard). Actual soft boil at full gameplay conditions reached white
  .910 and yolk 0 at 28.2s; hard boil at 66.5s, yolk .861. X peel and halve
  preserve all 54g edible and 6g discarded shell. Poached at 20.6s,
  white .880, yolk 0.
- Three raw eggs fill the mixing bowl with actual 108g white and 54g yolk;
  rejected fourth remains intact. Actual M mixing, SPACE transfer,
  blocked/unbeaten rejection, source empty only after receiving skillet
  accepts. Three egg omelette in 39.5s; actual one-egg scrambling with
  directed M input in 23.3s and 13 visible curds. Stirring set omelette did
  not convert it to scrambled.
- Actual service still scores 100/0/100, average67; all previous modes,
  controls and supplies reset correctly including four eggs and empty bowl.
- GPU renders verified recognizable independent white/yolk, clear peeled
  cross sections, poached, beaten, omelette and stylized scrambled curds.
  This first art pass remains stylized, and shell waste is logical mass,
  not a physical shell-breaking animation.

The test timings above are observations from this game, not real-food advice.
