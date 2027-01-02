# Bottle pouring

Existing controls remain: pick up oil/water, place the bottle over a pan, hold SPACE.
The existing 80 g/s requested rate and accepted-capacity contract are unchanged.
There is a brief physical tilt animation before a descending stream starts.

## Visual / interaction behavior

- The imported bottle is reparented under a scale-compensated visual wrapper
  named "Cooker Art" with a "Pour tilt" child. The grabbable root, physical
  scale, proxy renderer bounds, collider, root rotation and placement are
  never changed by pouring.
- The mouth is measured from the highest imported art mesh bound in the
  neutral pivot's local coordinates. When SPACE is held over a pan, the neck
  tilts toward that pan to face slightly downward. Releasing SPACE returns
  the artwork upright; releasing the bottle restores its neutral artwork
  immediately.
- The liquid begins at the actual tilted mouth and follows a descending
  ballistic trajectory (9.81 m/s², 0.30 m/s initial launch). The accepted
  transfer and visible tube use the same world-space impact endpoint;
  the tapered tube includes small trailing beads. There is one bounded
  dynamic mesh per bottle, with no particle-system rotation or scale packing.
- A per-frame swept trajectory checks colliders along the arc. Food supported
  by the receiving pan may intercept the stream and accepts runoff to that
  vessel at the actual impact. A different vessel, unsupported obstacle,
  submerged mouth, invalid footprint or a completely full pan rejects
  transfer. No mass is subtracted and the visible stream is hidden when
  nothing was accepted. Partial-capacity/last-supply streams shrink.
- The player path calls the pan's original AddLiquid method only after the
  impact has been validated. The existing public PourInto(Pan,float) is
  retained as the direct simulation/test API, not used by the interactive
  path.
- Spatial liquid integration can replace the SurfaceYAt helper with the
  pan's local height sampler; the landing solver already recalculates at
  the predicted XZ point.

## Validation

```sh
dotnet run --project Tools/PourTrajectoryHarness/PourTrajectoryHarness.csproj
```

13/13 mathematical checks, covering trajectory endpoint and curvature,
valid/invalid mouth height, vertical and horizontal launch, local higher
surface, bounded flight duration and invalid surface values.

Actual Unity checks still required: upright/tilted imported mesh alignment,
root pose preservation, SPACE input and accepted mass conservation, visible
curve origin/endpoint, food intercept and invalid external obstacle,
capacity and bottle depletion, clean teardown and shader visibility.
