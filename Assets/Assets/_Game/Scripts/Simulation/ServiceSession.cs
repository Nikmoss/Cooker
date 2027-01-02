using System.Collections.Generic;
using System.Linq;
using Cooker.Campaign;

// One shift. No scene/game-object references are stored in the progress.
public enum ServicePhase { Arriving, Cooking, Judged, Finished }

public sealed class ServiceSession
{
    // Presentation-only state owned by the active scene Plate.
    public static ServiceSession PresentedSession { get; set; }
    public static bool KitchenHudVisible => PresentedSession == null || PresentedSession.Phase == ServicePhase.Cooking;

    readonly List<PlateResult> results = new();
    public int OrderCount { get; }
    // One instance lives with the existing scene-independent ServiceSession.
    // No model is allocated for an ordinary session or Free Cooking.
    public SpyCampaign Campaign { get; }
    public CampaignArrival CampaignArrival { get; private set; }
    public int OrderIndex { get; private set; }
    public ServicePhase Phase { get; private set; } = ServicePhase.Arriving;
    public IReadOnlyList<PlateResult> Results => results;
    public PlateResult LastResult => results.Count == 0 ? null : results[results.Count - 1];

    public ServiceSession(int orderCount, bool enableCampaign = false)
    {
        OrderCount = System.Math.Max(1, orderCount);
        if (enableCampaign) Campaign = new SpyCampaign();
    }

    public CampaignArrival BeginCampaignTicket(string customer, string dish)
    {
        if (Campaign == null || Phase == ServicePhase.Finished) return null;
        customer = string.IsNullOrWhiteSpace(customer) ? "Guest" : customer.Trim();
        dish = string.IsNullOrWhiteSpace(dish) ? "Your order" : dish.Trim();
        // Authored first shift: Alex and Maya are the owner's observers; Theo
        // and any other customer are ordinary. No role is inferred from score.
        bool observer = (OrderIndex == 0 && customer == "Alex") ||
                        (OrderIndex == 1 && customer == "Maya");
        CampaignArrival = Campaign.BeginTicket(OrderIndex, customer, dish, observer);
        return CampaignArrival;
    }

    public bool Arrive()
    {
        if (Phase != ServicePhase.Arriving) return false;
        Phase = ServicePhase.Cooking;
        return true;
    }

    public bool Submit(PlateResult result)
    {
        if (Phase != ServicePhase.Cooking || result == null || !result.HasFood) return false;
        if (Campaign != null)
        {
            // An accepted submit has one matching arrival. Existing public service
            // APIs still reject empty / premature / repeated submissions as before.
            if (CampaignArrival == null || CampaignArrival.TicketIndex != OrderIndex) return false;
            // Intent is not part of this gameplay slice. Even an external fixture
            // cannot turn a plate mistake into deliberate misdirection here.
            Campaign.CompleteTicket(OrderIndex, result.Score, result.Evidence.Select(e =>
                new TechniqueEvidence(e.Ingredient, e.Technique, ExampleIntent.Unspecified)));
        }
        results.Add(result);
        Phase = ServicePhase.Judged;
        return true;
    }

    public bool Advance()
    {
        if (Phase != ServicePhase.Judged) return false;
        if (OrderIndex + 1 >= OrderCount)
        {
            Phase = ServicePhase.Finished;
            return false;
        }
        OrderIndex++;
        CampaignArrival = null;
        Phase = ServicePhase.Arriving;
        return true;
    }

    // Used only by the separate demo's explicit voluntary retry. An ordinary
    // story session cannot erase its accepted evidence by calling this.
    public bool RetryDemoCurrent()
    {
        if(Campaign!=null||Phase==ServicePhase.Finished)return false;
        if(Phase==ServicePhase.Judged)
        {
            if(results.Count!=OrderIndex+1)return false;
            results.RemoveAt(results.Count-1);
        }
        CampaignArrival=null;Phase=ServicePhase.Arriving;
        return true;
    }

    public int AverageScore
    {
        get
        {
            if (results.Count == 0) return 0;
            int total = 0;
            foreach (var result in results) total += result.Score;
            return (int)System.Math.Round((double)total / results.Count);
        }
    }
}
