# Controls and consistent cutting

Open the Kitchen scene and enter Play Mode. All Milestone 1 and 2 cooking and service controls remain unchanged.

## Pick up, move, rotate and drop

| Input | Action |
| --- | --- |
| Left click | Pick up an item / commit the displayed placement |
| Shift + left click | Gather neighboring pieces of the same ingredient |
| Mouse wheel | Adjust holding height |
| Hold right mouse button and move mouse | Free rotation of a single held item |
| Right click while holding a group | Rotate the formation 90° horizontally |
| Q / E | Turn a single item or group by 90° |
| F | Flip one held item by 180° (especially useful for searing steak) |
| Editor Esc / click | Cursor unlock / recapture; recapture does not drop an item |

The grab starts at the item's existing position, preserving the pickup offset. While holding, horizontal travel is calculated against a fixed drag plane instead of the changing height of the object under the cursor.

The colored footprint shows the actual snapped pose that will be used when dropped. A valid position is teal; an unsupported position is red. Placement checks the center for real support and uses the exact projected footprint for contact and stacking. A group is placed as one stable formation, low-to-high, including virtual supports from previously planned group members. Invalid drops leave the items held; you cannot accidentally leave a group floating outside the counter. When dropping over a liquid, the outline is projected onto its surface, but the object still lands at the physical base/support.

## Cutting

- Aim at a food item (or the gap between nearby pieces).
- Press **R** to switch between the two orthogonal blade directions.
- A green line appears over each piece that the blade can really cut. The preview and the C action share the exact same candidate snapshot.
- Near the middle of a piece, the line snaps to its exact midpoint for equal cuts. Hold **Ctrl** for a precise free cut instead.
- Press **C** once. Holding C does not repeat the cut.
- Only pieces of the selected ingredient that are fully spanned by the blade are cut. Slices smaller than 1.5 cm in the game's dimensions are rejected instead of creating slivers.

To make **16 even fries**, cut the whole potato down its center in one direction, turn the line 90° and cut both halves at their midpoint. You now have four quarters. In each direction, aim at the midpoint of each remaining row/column and cut. Shift + left click any nearby piece to gather the batch, then move it over the fryer and use the green footprint before dropping it.

The original physical food bounds and six-face thermal model are preserved. Cutting explicitly retains core temperature, cooked history, seasoning on existing faces, mass, and browned surfaces; the new cut face has no prior crust or seasoning. The original source collider and FoodState are disabled immediately when the two new pieces replace it.

## Validation

- Existing deterministic thermal/seasoning/order harness: 201/201 checks passed.
- Unity 6000.3.19f1 isolated Windows Play Mode: **60/60 real synthetic mouse and keyboard interaction checks passed**, zero runtime errors.
  - Pickup horizontal jump 0, held click picked only once, crossing cookware changed height only according to actual physical support, wheel height and Q/E/F/RMB rotations worked; invalid off-counter placement rejected.
  - Exact previewed placement equaled committed pose and snapped to the closest orthogonal rotation. No drop on re-press/held input.
  - Empty, edge and sliver cuts rejected; midpoint snap, Ctrl free cut, selection of one ingredient and full blade span verified.
  - Actual C/R input progressed 1→2→4→6→8→12→16 potato pieces, each 6.25g and 3×12×3 cm, total mass 100g. Thermal/peak/seasoning history carried correctly; new faces reset.
  - Shift+click gathered all 16; held RMB rotated the formation once; invalid group placement was rejected atomically; the exact 16 previewed fryer positions committed and all pieces were contained/supported, no duplicate colliders.
- Full actual service/cooking/art regression: 26/26 passed, zero runtime errors. Steak 158.8s core 59.07°C crust .603/1.017, four coarse fries 49.4s core 88.03°C/crust .682, ideal first ticket scored 100; incorrect second ticket 0; medium-well 170.2s scored 100. Shift average 67 and Enter/F1/Backspace/fresh stations unchanged. Combined actual Unity tests 86/86; full logs had no compiler or exception errors.
- Automated input uses virtual mouse and keyboard in Unity's real PlayerLoop; human mouse feel and standalone player build remain to be tested next.
