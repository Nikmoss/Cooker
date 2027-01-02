# Physical chili seasoning supply

Chili is a distinct, finite ingredient and flavor axis; black pepper is not
chili. The new red shaker appears on the actual advanced prep countertop at
(2.58, .115, .35) with 30g of powder. It has a real supported cylinder and
visible red cap/gram label. Use the same hold-and-SPACE shaker controls as
salt and pepper: direct ray hits deposit on the actual food face; accepted
vessel hits transfer the real powder grams into the receiver's composition.
Rejected or full vessel transfers do not debit the source. Finite direct
food and vessel transfers use the same .10g/dose conversion. Chili strength
2.4 gives a nominal .24g/sec before ray hit/face-area compensation. This
is a gameplay calibration, not real-world cooking advice.

Chili's MixIngredient ID is 13, appended after existing Salt (11) and Pepper
(12). SeasoningData.FlavorIngredient is explicit authored identity on all
three assets, independent of display names. TasteMix.PerGram(Chili) applies
320 chili load units per gram, distinct from salt and pepper. Component
ledger arrays and transfer loops include the new ID. Red fine flakes toast
with heat rather than dissolving like salt; red vessel color uses actual
composition. The shared per-food visual capacity protects all three colors.

This change does not alter original salt/pepper strengths, doses or IDs,
old recipe identity rules, thermal/scoring behavior, support/camera layout,
or the live plate/taste adapter owned in the companion integration work.
