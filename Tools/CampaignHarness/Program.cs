using System;
using System.Collections.Generic;
using System.Linq;
using Cooker.Campaign;

static class Program
{
    static int checks;
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception("FAIL: " + name);
        ++checks; Console.WriteLine("PASS: " + name);
    }
    static void Reject<T>(Action action, string name) where T : Exception
    {
        try { action(); } catch (T) { Check(true, name); return; }
        throw new Exception("FAIL (expected " + typeof(T).Name + "): " + name);
    }
    static TechniqueEvidence E(string ingredient, Technique technique, bool misleading = false) =>
        new TechniqueEvidence(ingredient, technique, misleading ? ExampleIntent.DeliberatelyMisleading : ExampleIntent.Unspecified);

    static void Main()
    {
        var c = new SpyCampaign();
        Check(c.Stage == StoryStage.Unrevealed && c.Ending == EndingLead.Undetermined, "new campaign hides the reveal");
        Check(c.Tickets.Count == 0 && c.Observations.Count == 0, "new campaign has no history");
        var first = c.BeginTicket(0, "Alex", "Steak and fries", true);
        Check(!first.IsReveal && !first.Dialogue.Contains("AI observers"), "first guest does not expose identity");
        Check(ReferenceEquals(first, c.BeginTicket(0, "Alex", "Steak and fries", true)), "repeated arrival returns same snapshot");
        Reject<InvalidOperationException>(() => c.BeginTicket(1, "Maya", "Fries", true), "cannot skip unserved ticket");
        Reject<InvalidOperationException>(() => c.BeginTicket(0, "Changed", "Steak and fries", true), "cannot change identity on reload");
        Reject<InvalidOperationException>(() => c.BeginTicket(0, "Alex", "Steak and fries", false), "cannot change observer assignment on reload");
        Reject<ArgumentOutOfRangeException>(() => c.CompleteTicket(0, 101, Array.Empty<TechniqueEvidence>()), "reject invalid score");
        Reject<ArgumentNullException>(() => c.CompleteTicket(0, 70, null), "reject missing evidence collection");
        Reject<ArgumentException>(() => c.CompleteTicket(0, 70, new TechniqueEvidence[] { null }), "reject null evidence item");
        Reject<ArgumentException>(() => c.CompleteTicket(0, 70, new[]{E("steak", Technique.Oversalted), E("STEAK", Technique.Oversalted, true)}), "reject contradictory intent before commit");
        Check(c.Tickets.Count == 0 && c.Observations.Count == 0, "invalid submissions do not mutate history");
        var supplied = new List<TechniqueEvidence> { E("steak", Technique.GoldenCrust), E("fries", Technique.Oversalted), E("FRIES", Technique.Oversalted) };
        var recorded = c.CompleteTicket(0, 73, supplied);
        supplied.Clear();
        Check(recorded.Score == 73 && recorded.Observations.Count == 2, "capture real score, positive and negative facts; deduplicate");
        Check(c.Observations.Count == 2 && c.ObservedTicketCount == 1, "evidence is independent of caller's mutable list");
        Check(c.Observations[1].Evidence.IsMistake && !c.Observations[0].Evidence.IsMistake, "classify only typed facts");
        Check(c.MisleadingTicketCount == 0 && c.Ending == EndingLead.Undetermined, "ordinary mistake not deliberate");
        Check(ReferenceEquals(recorded, c.CompleteTicket(0, 0, new[]{E("steak", Technique.Undercooked, true)})), "duplicate serve cannot rewrite result");
        Check(c.Observations.Count == 2 && c.MisleadingTicketCount == 0, "duplicate cannot add fake observations");
        var second = c.BeginTicket(1, "Maya", "Fries", true);
        Check(second.IsReveal && c.Stage == StoryStage.Revealed, "second arrival reveals only after observation");
        Check(second.Dialogue.Contains("AI observers") && second.Dialogue.Contains("oversalting the fries") && second.Dialogue.Contains("golden crust"), "reveal quotes both specific facts");
        Check(second.Dialogue.Contains("Steak and fries") && second.Dialogue.Contains("cook-off"), "reveal points to source dish and cook-off");
        Check(second.RevealedObservations.All(o => o.TicketIndex == 0 && o.Customer == "Alex"), "reveal cites earlier customer only");
        Check(second.RevealedObservations.Count == 2 && c.Ending == EndingLead.Undetermined, "reveal is not an ending");
        var next = c.CompleteTicket(1, 21, new[]{E("fries", Technique.Undercooked)});
        Check(next.Observations[0].Evidence.Description == "undercooking the fries", "specific second mistake recorded");
        Check(c.Stage == StoryStage.CookOffReady && c.Ending == EndingLead.ConventionalCookOff, "two observed tickets lead toward conventional cook-off");
        Check(second.RevealedObservations.Count == 2 && c.Observations.Count == 3, "reveal snapshot never absorbs later evidence");
        Check(ReferenceEquals(second, c.BeginTicket(1, "Maya", "Fries", true)), "reveal is idempotent on reload");
        Check(!c.BeginTicket(2, "Theo", "Steak", false).IsReveal, "reveal occurs only once");
        c.CompleteTicket(2, 0, new[]{ E("steak", Technique.Undercooked, true) });
        Check(c.Observations.Count == 3 && c.MisleadingTicketCount == 0, "ordinary customers do not feed spy dossier");
        Check(c.Tickets.Count == 3 && c.Tickets[2].Score == 0, "ordinary ticket still records score");

        var bad = new SpyCampaign();
        bad.BeginTicket(0, "Alex", "Steak", true);
        bad.CompleteTicket(0, 0, Array.Empty<TechniqueEvidence>());
        Check(bad.ObservedTicketCount == 0 && bad.MisleadingTicketCount == 0, "zero score alone creates no evidence or intent");
        Check(!bad.BeginTicket(1, "Maya", "Fries", true).IsReveal, "no invented reveal from score alone");
        bad.CompleteTicket(1, 15, new[]{E("fries", Technique.Oversalted, true), E("fries", Technique.Undercooked, true)});
        Check(bad.MisleadingTicketCount == 1 && bad.Ending == EndingLead.Undetermined, "many mistakes on one deliberate ticket count once");
        var delayed = bad.BeginTicket(2, "Theo", "Steak", true);
        Check(delayed.IsReveal && delayed.RevealedObservations.All(o=>o.TicketIndex==1), "reveal waits for actual evidence");
        bad.CompleteTicket(2, 10, new[]{E("steak", Technique.Overcooked, true)});
        Check(bad.MisleadingTicketCount == 2 && bad.Stage == StoryStage.CookOffReady && bad.Ending == EndingLead.AlternateCandidate, "two explicitly misleading observed tickets create alternate-ending candidate");
        Check(bad.Observations.Count == 3, "all concrete misleading examples retained");
        Reject<ArgumentException>(()=>E("steak", Technique.CorrectDoneness, true), "successful technique cannot be marked misleading");
        Reject<ArgumentException>(()=>E(" ", Technique.Burnt), "ingredient required");
        Reject<ArgumentOutOfRangeException>(()=>E("steak", (Technique)999), "unknown technique rejected");
        Reject<ArgumentOutOfRangeException>(()=>bad.BeginTicket(-1,"Theo","Steak",true), "negative index rejected");
        Reject<InvalidOperationException>(()=>bad.BeginTicket(4,"Theo","Steak",true), "skipping ticket index rejected");
        Reject<ArgumentOutOfRangeException>(()=>bad.CompleteTicket(3,60,Array.Empty<TechniqueEvidence>()), "cannot serve ticket before arrival");

        var ordinary = new SpyCampaign();
        ordinary.BeginTicket(0, "Alex", "Steak", true);
        ordinary.CompleteTicket(0, 0, new[]{E("steak", Technique.Oversalted),E("steak", Technique.Undercooked)});
        ordinary.BeginTicket(1, "Maya", "Fries", true);
        ordinary.CompleteTicket(1, 0, new[]{E("fries", Technique.Burnt)});
        Check(ordinary.Stage == StoryStage.CookOffReady && ordinary.MisleadingTicketCount == 0 && ordinary.Ending == EndingLead.ConventionalCookOff, "repeated poor scores and mistakes never imply deliberate behavior");
        var reset = new SpyCampaign();
        Check(reset.Stage == StoryStage.Unrevealed && reset.Ending == EndingLead.Undetermined && reset.Observations.Count == 0 && reset.Tickets.Count == 0,
            "new campaign instance resets all progress");
        Check(c.Observations.Count == 3 && bad.Observations.Count == 3, "independent campaign instances do not leak state");
        Console.WriteLine($"Campaign harness: {checks}/{checks} checks passed");
    }
}
