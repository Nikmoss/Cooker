using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Cooker.Campaign
{
    // These are structured observations, not deductions from a numeric score.
    public enum Technique { BalancedSalt, Oversalted, Undersalted, CorrectDoneness, Undercooked, Overcooked, GoldenCrust, Burnt, PaleCrust }
    public enum ExampleIntent { Unspecified, DeliberatelyMisleading }
    public enum StoryStage { Unrevealed, Revealed, CookOffReady }
    public enum EndingLead { Undetermined, ConventionalCookOff, AlternateCandidate }

    public sealed class TechniqueEvidence
    {
        public string Ingredient { get; }
        public Technique Technique { get; }
        public ExampleIntent Intent { get; }
        public bool IsMistake => Technique == Technique.Oversalted || Technique == Technique.Undersalted ||
            Technique == Technique.Undercooked || Technique == Technique.Overcooked ||
            Technique == Technique.Burnt || Technique == Technique.PaleCrust;

        public TechniqueEvidence(string ingredient, Technique technique, ExampleIntent intent = ExampleIntent.Unspecified)
        {
            if (string.IsNullOrWhiteSpace(ingredient)) throw new ArgumentException("Ingredient is required.", nameof(ingredient));
            if (!Enum.IsDefined(typeof(Technique), technique)) throw new ArgumentOutOfRangeException(nameof(technique));
            if (!Enum.IsDefined(typeof(ExampleIntent), intent)) throw new ArgumentOutOfRangeException(nameof(intent));
            Ingredient = ingredient.Trim();
            Technique = technique;
            Intent = intent;
            if (intent == ExampleIntent.DeliberatelyMisleading && !IsMistake)
                throw new ArgumentException("Only a specific mistake can be a misleading example.", nameof(intent));
        }

        public string Description
        {
            get
            {
                switch (Technique)
                {
                    case Technique.BalancedSalt: return $"balanced salt on the {Ingredient}";
                    case Technique.Oversalted: return $"oversalting the {Ingredient}";
                    case Technique.Undersalted: return $"undersalting the {Ingredient}";
                    case Technique.CorrectDoneness: return $"cooking the {Ingredient} to the requested doneness";
                    case Technique.Undercooked: return $"undercooking the {Ingredient}";
                    case Technique.Overcooked: return $"overcooking the {Ingredient}";
                    case Technique.GoldenCrust: return $"browning the {Ingredient} to a golden crust";
                    case Technique.Burnt: return $"burning the {Ingredient}";
                    case Technique.PaleCrust: return $"leaving the {Ingredient} without enough crust";
                    default: throw new InvalidOperationException("Unknown technique.");
                }
            }
        }
    }

    public sealed class SpyObservation
    {
        public int TicketIndex { get; }
        public string Customer { get; }
        public string Dish { get; }
        public TechniqueEvidence Evidence { get; }
        internal SpyObservation(int index, string customer, string dish, TechniqueEvidence evidence)
        { TicketIndex = index; Customer = customer; Dish = dish; Evidence = evidence; }
    }

    // Immutable arrival snapshot: the reveal can only quote earlier tickets.
    public sealed class CampaignArrival
    {
        public int TicketIndex { get; }
        public string Customer { get; }
        public string Dish { get; }
        public string Dialogue { get; }
        public bool IsReveal { get; }
        public IReadOnlyList<SpyObservation> RevealedObservations { get; }
        internal CampaignArrival(int index, string customer, string dish, string dialogue, IEnumerable<SpyObservation> reveal)
        {
            TicketIndex = index; Customer = customer; Dish = dish; Dialogue = dialogue;
            RevealedObservations = Array.AsReadOnly(reveal.ToArray());
            IsReveal = RevealedObservations.Count > 0;
        }
    }

    public sealed class TicketRecord
    {
        public int TicketIndex { get; }
        public int Score { get; }
        public IReadOnlyList<SpyObservation> Observations { get; }
        internal TicketRecord(int index, int score, IEnumerable<SpyObservation> observations)
        { TicketIndex = index; Score = score; Observations = Array.AsReadOnly(observations.ToArray()); }
    }

    // One instance per campaign run, owned by a future campaign integration.
    // No Unity references, randomness, networking, save file or mutable plate objects.
    public sealed class SpyCampaign
    {
        readonly List<SpyObservation> observations = new List<SpyObservation>();
        readonly List<TicketRecord> records = new List<TicketRecord>();
        readonly List<CampaignArrival> arrivals = new List<CampaignArrival>();
        readonly List<bool> observerAssignments = new List<bool>();
        readonly ReadOnlyCollection<SpyObservation> observationView;
        readonly ReadOnlyCollection<TicketRecord> recordView;
        bool revealed;

        public SpyCampaign()
        {
            observationView = observations.AsReadOnly();
            recordView = records.AsReadOnly();
        }

        public IReadOnlyList<SpyObservation> Observations => observationView;
        public IReadOnlyList<TicketRecord> Tickets => recordView;
        public int MisleadingTicketCount => observations.Where(o => o.Evidence.IsMistake &&
            o.Evidence.Intent == ExampleIntent.DeliberatelyMisleading).Select(o => o.TicketIndex).Distinct().Count();
        public int ObservedTicketCount => observations.Select(o => o.TicketIndex).Distinct().Count();
        public StoryStage Stage => !revealed ? StoryStage.Unrevealed :
            ObservedTicketCount >= 2 ? StoryStage.CookOffReady : StoryStage.Revealed;
        public EndingLead Ending => Stage != StoryStage.CookOffReady ? EndingLead.Undetermined :
            MisleadingTicketCount >= 2 ? EndingLead.AlternateCandidate : EndingLead.ConventionalCookOff;

        // The story configuration, not the player or score, assigns observers.
        // Indices start at zero and are monotonically increasing across the campaign.
        public CampaignArrival BeginTicket(int index, string customer, string dish, bool isObserver)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (string.IsNullOrWhiteSpace(customer)) throw new ArgumentException("Customer is required.", nameof(customer));
            if (string.IsNullOrWhiteSpace(dish)) throw new ArgumentException("Dish is required.", nameof(dish));
            customer = customer.Trim(); dish = dish.Trim();
            if (index < arrivals.Count)
            {
                var previous = arrivals[index];
                if (previous.Customer != customer || previous.Dish != dish || observerAssignments[index] != isObserver)
                    throw new InvalidOperationException("Conflicting ticket identity.");
                return previous; // Scene reload or repeated UI read.
            }
            if (index != arrivals.Count || records.Count != arrivals.Count)
                throw new InvalidOperationException("Finish the current ticket before starting the next one.");

            var reveal = !revealed && observations.Count > 0 ? observations.ToArray() : Array.Empty<SpyObservation>();
            string dialogue;
            if (reveal.Length > 0)
            {
                // The dossier is exact; preview only the first three facts in dialogue.
                string recalled = string.Join("; ", reveal.Take(3).Select(o => o.Evidence.Description + " (" + o.Dish + ")"));
                dialogue = "The owner: Those customers were my AI observers. They recorded " + recalled +
                    ". They'll learn from every plate. Let's see who wins the cook-off.";
                revealed = true;
            }
            else if (!revealed)
                dialogue = isObserver ? "I'll be watching how you cook this. Every little detail matters." :
                    "I've been looking forward to this dish.";
            else
                dialogue = "The next dish is another lesson. The cook-off is getting closer.";

            var arrival = new CampaignArrival(index, customer, dish, dialogue, reveal);
            arrivals.Add(arrival); observerAssignments.Add(isObserver);
            return arrival;
        }

        // Call only after a real accepted service submission. Duplicate calls never
        // replace the captured score or evidence, including after a scene reload.
        // An empty evidence list is legitimate; a low score alone teaches no technique.
        public TicketRecord CompleteTicket(int index, int score, IEnumerable<TechniqueEvidence> evidence)
        {
            if (index < 0 || index >= arrivals.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (index < records.Count) return records[index];
            if (index != records.Count) throw new InvalidOperationException("Tickets must complete in order.");
            if (score < 0 || score > 100) throw new ArgumentOutOfRangeException(nameof(score));
            if (evidence == null) throw new ArgumentNullException(nameof(evidence));
            var supplied = evidence.ToArray();
            if (supplied.Any(e => e == null)) throw new ArgumentException("Evidence cannot contain null.", nameof(evidence));
            var arrival = arrivals[index];
            var captured = new List<SpyObservation>();
            if (observerAssignments[index])
            {
                // One fact per technique/ingredient on a given ticket. Reject contradictory
                // intent rather than silently upgrading a mistake to deliberate sabotage.
                foreach (var group in supplied.GroupBy(e => new { Ingredient = e.Ingredient.ToUpperInvariant(), e.Technique }))
                {
                    if (group.Select(e => e.Intent).Distinct().Count() > 1)
                        throw new ArgumentException("Conflicting intent for the same observation.", nameof(evidence));
                    captured.Add(new SpyObservation(index, arrival.Customer, arrival.Dish, group.First()));
                }
            }
            var record = new TicketRecord(index, score, captured);
            records.Add(record); observations.AddRange(captured);
            return record;
        }
    }
}
