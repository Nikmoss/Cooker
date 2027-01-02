using UnityEngine;

// Small deterministic gates shared by the runtime audio observer/tests.
public static class KitchenSfxPolicy
{
    public static float PourStrength(bool active,float accepted,float gramsPerSecond,float dt)
    {
        if(!active || accepted<=.00001f || dt<=0f)return 0f;
        return Mathf.Sqrt(Mathf.Clamp01(accepted/Mathf.Max(.000001f,gramsPerSecond*dt)));
    }

    public static bool ImpactAccent(float strength,float sinceEvent,float sinceShot)
    {
        if(strength<.045f || sinceShot<.16f)return false;
        return sinceEvent>.23f || (strength>=.37f && sinceShot>=.36f);
    }

    public static bool AcceptedShell(float mass,float oldMass,float shell,float oldShell) =>
        mass>oldMass+.001f && shell>oldShell+.001f;

    public static bool MixingAdvanced(float mass,float oldMass,float progress,float oldProgress) =>
        Mathf.Abs(mass-oldMass)<.001f && progress>oldProgress+.00001f;

    public static float Fade(float current,bool active,float target,float attack,float release,float dt)
    {
        float requested=active?Mathf.Clamp(target,0f,.65f):0f;
        return Mathf.MoveTowards(current,requested,Mathf.Max(0f,requested>current?attack:release)*Mathf.Max(0f,dt));
    }
}
