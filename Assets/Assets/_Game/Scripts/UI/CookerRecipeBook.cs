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
                "Fry in K, remove when both core and color are right, then season. Plate both and press Enter."
            },
            "For ticket seasoning: steak salt 2–5 and pepper 1.5–3 per broad face; fries each seasoning .5–1.5 total."),
        new Entry("Crispy fries", "CAMPAIGN TICKET", "Even cuts, hot oil, and a crisp golden outside.",
            "At least 80g • 88–100°C peak core • .50–1.30 crust • salt and pepper .5–1.5 each, total.",
            new[] {
                "Use C to cut the potato; R changes the direction. Snap successive cuts through the middle for 16 even fries.",
                "Shift + LMB gathers the neighboring fries. Place them in the fryer (K), using the valid footprint.",
                "Watch the color and core together; smaller cuts cook much faster. Remove the batch before it burns.",
                "Season the cooked fries, plate them and press Enter if a customer ordered fries."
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
            "Stir before the omelette sets. A full bowl or invalid pour does not consume any egg.")
    };
}
