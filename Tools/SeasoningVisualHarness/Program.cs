using System;
using UnityEngine;

static class Program
{
    static int checks;
    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: "+name);
        checks++;
        Console.WriteLine("PASS: "+name);
    }

    static void Main()
    {
        float fresh = SeasoningAppearance.SaltRemaining(1f,20,.3f,3);
        float cook = SeasoningAppearance.SaltRemaining(fresh,150,.25f,80);
        float finishing = SeasoningAppearance.SaltRemaining(1f,55,.05f,10);
        Check(fresh>.95f,"raw salt remains readable in the first few seconds");
        Check(cook<.15f,"pre-sear salt substantially dissolves during prolonged heat");
        Check(finishing>.9f,"salt on a rested dry crust retains the crystalline finish");
        Check(SeasoningAppearance.SaltRemaining(1,100,.9f,8) <
            SeasoningAppearance.SaltRemaining(1,100,.05f,8),"wet surface dissolves crystals faster");
        Check(SeasoningAppearance.SaltRemaining(.4f,20,.3f,1)<.4f,
            "rest cannot regenerate dissolved salt");
        Check(SeasoningAppearance.SaltRemaining(.4f,100,1,-1)==.4f,
            "negative delta time does not regrow salt");

        float rawPepper=SeasoningAppearance.PepperToast(0,20,.3f,10);
        float toasted=SeasoningAppearance.PepperToast(rawPepper,170,.15f,40);
        Check(rawPepper==0,"cold pepper doesn't toast");
        Check(toasted>.85f,"hot seared pepper darkens substantially");
        Check(Math.Abs(SeasoningAppearance.PepperToast(toasted,20,.3f,30)-toasted)<1e-6,
            "cooling does not reverse pepper toasting");
        Check(SeasoningAppearance.PepperToast(0,50,.05f,3)==0,
            "finishing pepper is fresh despite previous food doneness");
        foreach(float fps in new[]{30f,60f,120f})
        {
            float salt=1f, pepper=0f;
            for(int i=0;i<30*fps;i++)
            {
                salt=SeasoningAppearance.SaltRemaining(salt,115,.35f,1f/fps);
                pepper=SeasoningAppearance.PepperToast(pepper,150,.15f,1f/fps);
            }
            Check(Math.Abs(salt-SeasoningAppearance.SaltRemaining(1f,115,.35f,30))<.0002f &&
                Math.Abs(pepper-SeasoningAppearance.PepperToast(0,150,.15f,30))<.0002f,
                fps+" fps visual aging is time-step stable");
        }

        // Salt hits on the exterior retain local placement and side across a
        // cut, while the central boundary is not duplicated and fresh cut sides
        // receive no inherited samples.
        Vector3 p=new(.35f,.5f,-.2f);
        Check(!SeasoningAppearance.TryRemapCut(p,0,0,-.5f,0f,3,out _),"grain is not copied onto the opposite half");
        Check(SeasoningAppearance.TryRemapCut(p,0,0,0f,.5f,2,out var right) &&
            Math.Abs(right.x-.2f)<1e-6f && right.y==p.y && right.z==p.z,
            "right half normalized placement preserves both tangent coordinates");
        Check(!SeasoningAppearance.TryRemapCut(new(0,.5f,0),0,0,-.5f,0f,3,out _) &&
            SeasoningAppearance.TryRemapCut(new(0,.5f,0),0,0,0f,.5f,2,out _),
            "exact cut-boundary hit belongs to one child only");
        Check(!SeasoningAppearance.TryRemapCut(new(.5f,0,0),3,0,-.5f,0f,3,out _),
            "fresh cut face never inherits old exterior grain");
        Check(SeasoningAppearance.TryRemapCut(new(.5f,0,0),3,0,0f,.5f,2,out var exterior) &&
            exterior.x==.5f,"surviving exterior edge keeps its grain");
        Check(SeasoningAppearance.TryRemapCut(right,0,2,-.5f,0f,4,out var repeated) &&
            Math.Abs(repeated.z-.1f)<1e-6f,"subsequent perpendicular cut remaps inherited position");
        Check(!SeasoningAppearance.TryRemapCut(p,0,-1,-.5f,.5f,2,out _),"invalid cut axis safely rejected");

        // A cap initially filled entirely by salt must make room for a
        // subsequent pepper pass; a full pepper list cannot starve salt either.
        Check(!SeasoningAppearance.EvictOwnType(1,512),
            "one pepper sample in a full salt list does not evict itself");
        Check(SeasoningAppearance.EvictOwnType(256,512),
            "a type at half capacity evicts its oldest own sample");
        int saltCount=512, pepperCount=0;
        for(int i=0;i<350;i++)
        {
            if(!SeasoningAppearance.EvictOwnType(pepperCount,512))
            {
                pepperCount++;saltCount--;
            }
        }
        Check(pepperCount==256 && saltCount==256,
            "a substantial pepper pass after saturated salt earns half the cap");
        for(int i=0;i<350;i++)
        {
            if(!SeasoningAppearance.EvictOwnType(saltCount,512))
            {
                saltCount++;pepperCount--;
            }
        }
        Check(pepperCount==256 && saltCount==256,
            "later salt cannot erase the pepper appearance");

        Check(!SeasoningAppearance.EvictOwnType(170,512,3)&&SeasoningAppearance.EvictOwnType(171,512,3),
            "chili has a fair third of the shared grain budget when all seasonings are present");
        int[] counts={256,256,0};
        for(int i=0;i<350;i++)
        {
            if(SeasoningAppearance.EvictOwnType(counts[2],512,3))continue;
            int victim=counts[0]>=counts[1]?0:1;
            counts[victim]--;counts[2]++;
        }
        Check(counts[2]==171&&counts[0]>=170&&counts[1]>=170&&counts[0]+counts[1]+counts[2]==512,
            "third red grain pass cannot erase either previously visible seasoning");
        Console.WriteLine($"Seasoning visual appearance: {checks}/{checks} checks passed");
    }
}
