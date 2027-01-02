using System;

// Runtime selection is append-only; Normal=0 preserves scene/prefab defaults.
// Flow is a dose multiplier, not a second ingredient, grade, or stock ledger.
public enum SeasoningFlowMode { Normal=0, Fine=1, Coarse=2 }

public static class SeasoningFlowPolicy
{
    static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n);
    public static float Multiplier(SeasoningFlowMode mode)=>mode==SeasoningFlowMode.Fine?.5f:
        mode==SeasoningFlowMode.Coarse?6f:1f;
    public static string Label(SeasoningFlowMode mode)=>mode==SeasoningFlowMode.Fine?"FINE":
        mode==SeasoningFlowMode.Coarse?"COARSE":"NORMAL";

    // Direct selection is idempotent and can be held, so editor or keyboard
    // edge timing is not part of correctness. Simultaneous keys prefer fine.
    public static SeasoningFlowMode Select(SeasoningFlowMode current,bool fine,bool normal,bool coarse)
        =>fine?SeasoningFlowMode.Fine:normal?SeasoningFlowMode.Normal:coarse?SeasoningFlowMode.Coarse:current;

    // Normal retains the exact original per-ray arithmetic. All downstream
    // face compensation, hit geometry, receiver acceptance and stock debits
    // retain their existing contract.
    public static float DosePerRay(float strength,float interval,int rayCount,SeasoningFlowMode mode)
        =>!Finite(strength)||!Finite(interval)||strength<=0f||interval<=0f||rayCount<=0?0f:
            Math.Max(0f,strength)*interval/rayCount*Multiplier(mode);

    public static float NominalGramsPerSecond(float strength,float gramsPerDose,SeasoningFlowMode mode)
        =>!Finite(strength)||!Finite(gramsPerDose)||strength<=0f||gramsPerDose<=0f?0f:
            strength*gramsPerDose*Multiplier(mode);

    // Visual samples are not mass authority. Keep Normal's original 0.5
    // threshold/pitch, and make other rates visibly/audibly distinguishable.
    public static float VisibleSampleChance(SeasoningFlowMode mode)=>mode==SeasoningFlowMode.Fine?.32f:
        mode==SeasoningFlowMode.Coarse?.94f:.5f;
    public static float Pitch(SeasoningFlowMode mode)=>mode==SeasoningFlowMode.Fine?.96f:
        mode==SeasoningFlowMode.Coarse?1.08f:1f;
}
