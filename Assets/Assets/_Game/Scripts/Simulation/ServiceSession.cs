using System.Collections.Generic;

// One shift. No scene/game-object references are stored in the progress.
public enum ServicePhase { Arriving, Cooking, Judged, Finished }

public sealed class ServiceSession
{
    readonly List<PlateResult> results = new();
    public int OrderCount { get; }
    public int OrderIndex { get; private set; }
    public ServicePhase Phase { get; private set; } = ServicePhase.Arriving;
    public IReadOnlyList<PlateResult> Results => results;
    public PlateResult LastResult => results.Count == 0 ? null : results[results.Count - 1];

    public ServiceSession(int orderCount)
    {
        OrderCount = System.Math.Max(1, orderCount);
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
        Phase = ServicePhase.Arriving;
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
