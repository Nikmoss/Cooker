// A player-facing handbook, deliberately independent of scoring/order data.
// These are compressed-gameplay targets and techniques, not real-food advice.
public static class CookerRecipeBook
{
    public sealed class Entry
    {
        public readonly string Name, Badge, Description, Target, Note;
        public readonly string[] Steps;
        public Entry(string name, string badge, string description, string target,
                     string[] steps, string note)
        {
            Name = name; Badge = badge; Description = description; Target = target;
            Steps = steps; Note = note;
        }
    }

    public static readonly Entry[] Entries =
    {
        new Entry("Steak & fries", "CAMPAIGN TICKET", "Medium-rare steak with a proper sear and golden fries.",
            "Steak: 58–68°C peak core • both crusts .60–1.30 • at least 280g. Fries: 88–100°C • .50–1.30 • at least 80g.",
            new[] {
                "Season both broad sides of the steak. Start the skillet (H); a shallow film of oil is optional.",
                "Sear one broad face to a good crust, flip (F), then sear the second. Add butter and hold B to baste.",
                "Remove the steak near the lower target and allow carry-over. Cut the potato into even fries; gather with Shift + LMB.",
                "Drop fries into the basket, fry with K, lift by its handle and tap SPACE over the plate. Season and serve."
            },
            "For ticket seasoning: steak salt 2–5 and pepper 1.5–3 per broad face; fries each seasoning .5–1.5 total."),
        new Entry("Crispy fries", "CAMPAIGN TICKET", "Even cuts, hot oil, and a crisp golden outside.",
            "At least 80g • 88–100°C peak core • .50–1.30 crust • salt and pepper .5–1.5 each, total.",
            new[] {
                "Use C to cut the potato; R changes the direction. Snap successive cuts through the middle for 16 even fries.",
                "Shift + LMB gathers neighboring fries. Drop them into the wire basket and turn on the fryer (K).",
                "Watch color and core; smaller cuts cook faster. Pick up the basket by its handle before they burn.",
                "Aim the held basket at the plate and tap SPACE to tip. Return it to the fryer with LMB, then season and serve."
            },
            "Keep the fries together and avoid adding unrequested steak. F1 toggles the detailed game readings."),
        new Entry("Medium-well steak", "CAMPAIGN TICKET", "A darker, cooked-through center with balanced crust.",
            "68–76°C peak core • both crusts .60–1.30 • at least 280g.",
            new[] {
                "Season both broad faces, then preheat the skillet (H).",
                "Sear both faces and add butter. Hold B for active basting, flipping to keep heating even.",
                "Allow the core to reach this higher game target. Rest and plate the steak alone for the applicable ticket."
            },
            "Ticket seasoning: salt 2–5 and pepper 1.5–3 on each broad face. Burnt crust and extra items cost points."),
        new Entry("Pan-roasted chicken", "FREE COOKING", "A golden skinless breast with pale opaque flesh.",
            "Game target: about 74°C core. Example balanced cook: roughly 114 seconds.",
            new[] {
                "Take the chicken breast from the right prep counter and season it.",
                "Pour a shallow film of oil into the skillet, turn H on, and sear each broad face to about .5 browning.",
                "Add butter and actively baste with B. Flip regularly while the center finishes, then remove and rest."
            },
            "The example used about 25g oil. Heat, oil coverage, thickness and flipping alter the actual game time."),
        new Entry("Seared salmon", "FREE COOKING", "A delicate fillet with pale fat seams and a golden sear.",
            "Game target: about 63°C core. Example balanced cook: roughly 87 seconds.",
            new[] {
                "Pick up the salmon from the right prep counter. Season both broad sides.",
                "Use a shallow film of oil in the skillet (H), searing each face to about .5 browning.",
                "Add butter, baste and flip regularly. Remove as the core approaches the target to avoid overcooking."
            },
            "The salmon finishes sooner than the chicken. These are tested game examples, not mandatory fixed timers."),
        new Entry("Boiled eggs", "FREE COOKING", "Soft, medium or hard yolks, with set whites.",
            "Full hot-water contact: soft ~30–40s • medium ~50s • hard ~60–70s.",
            new[] {
                "Place an intact egg in the water pot (J) and switch the heat on.",
                "Watch the egg's white and yolk state. Lift the egg after the white sets.",
                "While holding it, press X to peel. Press X again over a clear support to make two genuine egg halves."
            },
            "The egg's actual immersion and carry-over change the result. A raw egg cannot be peeled, cut or seasoned."),
        new Entry("Fried & flipped eggs", "FREE COOKING", "Sunny-side up, over-easy, over-medium or over-hard.",
            "On an established medium skillet, sunny-side white sets around 30s in the game.",
            new[] {
                "Hold a raw egg above an unobstructed shallow skillet (H). Press X to crack it.",
                "Let the white set around the glossy yolk. A loose raw egg cannot be picked up.",
                "For over-easy, lift the set egg, press F to flip and put it back briefly. Longer contact sets the yolk further.",
                "Lift and plate when you have the desired set and color."
            },
            "A brief flip of around 5s can make over-easy under tested game conditions; contact and heat matter."),
        new Entry("Poached eggs", "FREE COOKING", "An opaque white enclosing a soft yolk.",
            "Clean water at least 3.2cm deep; runny poach ~25–30s at full warm-water contact.",
            new[] {
                "Prepare the water pot (J) with enough clean water. Keep fat low.",
                "Hold a raw egg over the water and press X. The white surrounds the yolk.",
                "Observe the white setting and lift the egg when the desired yolk state is reached."
            },
            "Shallow water or deep oil does not count as poaching. Timing varies with actual local liquid depth and temperature."),
        new Entry("Omelette & scrambled eggs", "FREE COOKING", "Use the same beaten base, then choose a set or stirred finish.",
            "Up to 3 eggs in one bowl. Mix until beaten; pour into an unobstructed shallow skillet.",
            new[] {
                "Hold a raw egg above the mixing bowl and press X to crack it into the bowl.",
                "Pick up the bowl, hold M until beaten, then aim over the skillet (H) and press Space to pour.",
                "Leave the mixture to set for an omelette, or put the bowl down and hold M while aiming at the unset egg to scramble.",
                "Lift and plate after the mixture sets to your desired finish."
            },
            "Stir before the omelette sets. A full bowl or invalid pour does not consume any egg."),
        new Entry("Meringue", "FREE COOKING", "Whisk separated egg white into a stable airy foam.",
            "36g white + 45g sugar. Whisk until Meringue is displayed.",
            new[] {
                "Hold one raw egg over the larger mixing bowl and press Shift + X. The other fraction is saved in a nearby cup.",
                "Hold the sugar jar above this bowl and Space until the HUD shows about 45g sugar.",
                "Hold M to whisk, or drop the bowl near the mixer base and press N. Watch the mixture grow airy.",
                "Press P over the open oven tray for a real portion. O powers the oven; Shift+O selects 100°C, L closes. Bake until actual set and dried."
            },
            "Yolk or oil contamination prevents foam. Low oven heat and real moisture loss give the baked foam its set; too much heat browns it."),
        new Entry("Dough", "FREE COOKING", "Knead flour and measured liquid into a cohesive dough.",
            "100g flour + 62g water. Milk can hydrate flour too.",
            new[] {
                "Hold the flour jar over the large mixing bowl; hold Space until 100g is in the bowl.",
                "Use the existing water bottle and Space to meter roughly 62g of water.",
                "Hold M to knead, or place the bowl near the mixer base and toggle N. Wait for Dough.",
                "Press P over the open oven tray for a real dough portion. O heats to 180°C; L closes. Watch core, set and crust; open to remove."
            },
            "An overly wet or dry ratio will not develop. Actual baking turns the same portion into bread; a raw center or burnt crust is not the goal."),
        new Entry("Mayonnaise", "FREE COOKING", "Build an emulsion without flooding the yolk with oil.",
            "18g yolk or 54g whole egg + 6g lemon + about 60g oil. Keep cool and incorporate gradually.",
            new[] {
                "Crack one egg into the bowl with X, or use Ctrl + X for a richer yolk-only mayonnaise.",
                "Add about 6g lemon with SPACE. Hold shaker and choose 1/2/3 for fine/normal/coarse salt flow.",
                "Whisk with M or dock the bowl and press N. Add oil in small SPACE pulses, mixing between each.",
                "When Mayonnaise appears, G with the spoon over the bowl, SPACE over the plate, then hold M and sweep over sauce to style live."
            },
            "Whole egg gives a lighter mayonnaise; yolk makes a richer one. Excess loose oil can split it; do not heat."),
        new Entry("Hollandaise", "FREE COOKING", "A gently warmed yolk-and-butter emulsion.",
            "18g yolk + 6g lemon juice + 40g butter. Aim for 60–69°C in the bowl.",
            new[] {
                "Separate an egg with Ctrl + X over the large bowl. Add 6g lemon juice with the jar.",
                "Prepare deep clean water in the pot (J). Hover the held bowl close above the warm water and hold M.",
                "Cut butter into small pieces; hold each above the placed bowl and press Space. Warm and whisk between additions.",
                "When Hollandaise is displayed, remove from heat, then hold over a clear support and press P."
            },
            "Watch the actual bowl temperature. Overheating can curdle it; cold butter cannot finish the emulsion."),
        new Entry("Custard", "FREE COOKING", "Heat and stir a yolk, milk and sugar base to thicken it.",
            "18g yolk + 120g milk + 20g sugar. Bowl temperature around 70–84°C.",
            new[] {
                "Separate one egg over the large bowl with Ctrl + X. Add milk and sugar with their jars.",
                "Heat deep clean water in the pot (J), then hover the bowl close over the water. Scroll adjusts held height.",
                "Hold M to stir while watching the bowl temperature and thickening. Lift it away before it overheats.",
                "For baked custard, pour the real base into the open oven tray or P a portion. Select 140°C and L close; remove when set."
            },
            "Cold stirring alone cannot set custard. Use moderate actual heat and check the core: long overheating can damage the protein set."),
        new Entry("Crispy breading", "FREE COOKING", "Coat a raw piece with flour, real egg wash and breadcrumbs.",
            "Flour → beaten egg wash → crumbs. Coating uses actual finite tray contents.",
            new[] {
                "Crack eggs into either mixing bowl and hold M until beaten. Move above the empty EGG WASH tray and press Space.",
                "Drop a raw piece into FLOUR with LMB. Pick it up, F to flip and drop again for the other face.",
                "Repeat both faces in EGG WASH. For double coating repeat flour and wash, then put both faces in CRUMBS.",
                "Cook in H or K. Watch the actual coated surfaces; no need to hold Space to coat."
            },
            "No wash means no crumb adhesion. The flour jar refills the flour tray; only raw pieces can be coated."),
        new Entry("Flour-water batter", "FREE COOKING", "Mix a wetter flour-and-water batter, then dip raw ingredients.",
            "100g flour + roughly 120g water; whisk into a distinct Batter mixture.",
            new[] {
                "Pour flour from its jar and water from the original bottle into the large mixing bowl using Space.",
                "Hold M to whisk or dock the bowl and press N until Batter is shown.",
                "Rest the bowl on the counter; drop a raw piece into it to coat the contacting face. Pick up, F flip, and drop again.",
                "Lift the coated piece and cook it in hot oil. The bowl loses actual batter grams with each contact."
            },
            "A drier mixture becomes dough instead. Batter and egg wash are distinct, with real ingredient mass.")
    };
}
