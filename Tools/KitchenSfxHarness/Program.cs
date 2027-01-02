using System;
static class Program
{
    static int checks;
    static void Check(bool v,string label){if(!v)throw new Exception("FAIL: "+label);checks++;Console.WriteLine("PASS: "+label);}
    static bool Near(float a,float b)=>Math.Abs(a-b)<.00001f;
    static void Main()
    {
        Check(Near(KitchenSfxPolicy.PourStrength(true,80f/60,80,1f/60),1),"full actual accepted flow drives full loop gain");
        Check(Near(KitchenSfxPolicy.PourStrength(true,20f/60,80,1f/60),.5f),"partial-capacity stream softens the loop");
        Check(KitchenSfxPolicy.PourStrength(false,1,80,1f/60)==0,"held/idle bottle cannot make fake loop");
        Check(KitchenSfxPolicy.PourStrength(true,0,80,1f/60)==0,"blocked/full pan makes no pour loop");
        Check(KitchenSfxPolicy.PourStrength(true,1,80,0)==0,"zero dt makes no phantom flow");
        Check(KitchenSfxPolicy.ImpactAccent(.14f,1,1),"first cold pour ripple produces one accent");
        int count=1;float last=0;
        for(int i=1;i<=30;i++)if(KitchenSfxPolicy.ImpactAccent(.14f,.095f,.095f*i-last)){count++;last=.095f*i;}
        Check(count==1,"continuous 10 Hz cosmetic ripples do not spam one-shots");
        Check(!KitchenSfxPolicy.ImpactAccent(.55f,.08f,.08f),"strong but simultaneous impact respects minimum interval");
        Check(KitchenSfxPolicy.ImpactAccent(.55f,.09f,.40f),"strong discrete immersion can add a later accent");
        Check(!KitchenSfxPolicy.ImpactAccent(.01f,.8f,1f),"tiny invisible ripple stays silent");
        Check(KitchenSfxPolicy.ImpactAccent(.14f,.35f,.4f),"new pour after pause accents again");
        Check(!KitchenSfxPolicy.AcceptedShell(54,54,6,6),"baseline/reset bowl state emits no crack");
        Check(KitchenSfxPolicy.AcceptedShell(108,54,12,6),"actual accepted new egg emits crack");
        Check(!KitchenSfxPolicy.AcceptedShell(0,108,0,12),"bowl pouring/emptying does not crack");
        Check(!KitchenSfxPolicy.AcceptedShell(108,54,6,6),"other added mass isn't a shell event");
        Check(KitchenSfxPolicy.MixingAdvanced(54,54,.43f,.40f),"actual mixing progress drives whisk");
        Check(!KitchenSfxPolicy.MixingAdvanced(54,54,1f,1f),"idle/beaten bowl stays silent");
        Check(!KitchenSfxPolicy.MixingAdvanced(108,54,.45f,.40f),"ingredient deposit is not whisking");
        Check(!KitchenSfxPolicy.MixingAdvanced(54,54,.30f,.50f),"mix reset isn't whisking");
        float gain=0;
        foreach(float fps in new[]{30f,60f,120f})
        {
            gain=0;
            for(int i=0;i<fps*.1;i++)gain=KitchenSfxPolicy.Fade(gain,true,.25f,3.8f,1.75f,1f/fps);
            Check(Near(gain,.25f),$"{fps} FPS fade reaches target smoothly");
            for(int i=0;i<fps*.2;i++)gain=KitchenSfxPolicy.Fade(gain,false,.25f,3.8f,1.75f,1f/fps);
            Check(Near(gain,0),$"{fps} FPS release settles at silence");
        }
        Check(KitchenSfxPolicy.Fade(.3f,true,99f,10f,10f,1f)<=.65f,"loop source gain bounded");
        Console.WriteLine($"Kitchen SFX event policy: {checks}/{checks} checks passed");
    }
}
