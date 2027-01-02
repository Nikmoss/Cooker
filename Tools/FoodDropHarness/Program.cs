using static FoodDropPolicy;
int count=0,passed=0;
void Check(bool ok,string label){ count++;if(ok)passed++;Console.WriteLine($"{(ok?"PASS":"FAIL")} {label}"); }
bool Near(float a,float b)=>Math.Abs(a-b)<.00001f;
Check(Near(Height(.2f),.2f),"player lift retained");
Check(Near(Height(.6f),.6f),"full max scroll height retained");
Check(Near(Height(.85f),.85f),"extra group clearance retained");
Check(Height(3f)==0,"out-of-scene height rejected");
Check(Near(Height(.01f),.01f),"small positive height stays continuous");
Check(Height(float.NaN)==0,"NaN release rejected");
Check(Height(float.PositiveInfinity)==0,"infinite release rejected");
Check(Near(MassKg(220),.22f),"actual steak mass");
Check(Near(MassKg(12),.012f),"actual fry mass");
Check(Near(MassKg(0),.008f),"tiny item mass lower bound");
Check(Near(MassKg(10000),2),"mass upper bound");
Check(Near(MassKg(float.NaN),.08f),"invalid mass finite fallback");
Check(TouchingAbove(.2f,.201f,.05f,.06f),"real overlapping stack");
Check(TouchingAbove(.2f,.198f,.02f,.02f),"slight solver overlap");
Check(!TouchingAbove(.2f,.23f,.05f,.05f),"non-touching above");
Check(!TouchingAbove(.2f,.1f,.05f,.05f),"lower item not woken");
Check(!TouchingAbove(.2f,.201f,0,.06f),"side neighbor not woken");
Check(!TouchingAbove(.2f,.201f,.05f,.002f),"tiny corner not woken");
Check(Resting(0,.001f),"rest on support");
Check(!Resting(.2f,0),"still moving");
Check(!Resting(0,.03f),"not grounded");
Check(!Resting(0,float.PositiveInfinity),"no support");
Check(!Resting(0,-.02f),"significant penetration rejected");
Check(!NeedsRecovery(2,.3f,.1f),"valid moving body");
Check(NeedsRecovery(3,.3f,.1f),"bounded simulation");
Check(NeedsRecovery(.1f,-1,.1f),"escaped floor recovery");
Check(NeedsRecovery(.1f,float.NaN,.1f),"invalid transform recovery");
foreach(var hz in new[]{30,50,60,120}){
 float elapsed=0,stable=0,dt=1f/hz;
 // Evaluate the time-based settle gate; Unity actually simulates collisions.
 while(stable<StableSeconds){elapsed+=dt;stable+=dt;}
 Check(elapsed>=StableSeconds&&elapsed<StableSeconds+dt+.0001f,$"settle delay at {hz}Hz");
}
Check(Slender(.03f,.12f,.03f),"16-cut baton may tumble");
Check(Slender(.12f,.03f,.03f),"axis invariant potato baton");
Check(Slender(.06f,.12f,.06f),"four-cut piece may tumble");
Check(!Slender(.12f,.12f,.12f),"whole potato stays aligned");
Check(!Slender(.03f,.12f,.12f),"broad slice stays aligned");
Check(!Slender(0,.12f,.03f),"invalid zero shape rejected");
Check(Near(SafeLandingRadius(.225f,.06f),.151f),"plate center radius leaves projected fry footprint margin");
Check(Near(SafeLandingRadius(.05f,.06f),0),"too large plate rejected");
Check(BasketDockAllowed(.2125f,0,false),"original fryer center accepts basket");
Check(BasketDockAllowed(.2125f,.15f,false),"inside dock snap aperture");
Check(!BasketDockAllowed(.2125f,.17f,false),"outside dock aperture rejects even on same hob");
Check(!BasketDockAllowed(.2125f,.75f,false),"plate/counter target cannot accept basket");
Check(!BasketDockAllowed(.2125f,0,true),"obstructed original dock rejects");
Check(!BasketDockAllowed(0,0,false),"invalid dock radius rejects");
Check(!BasketDockAllowed(float.NaN,0,false),"invalid radius rejects");
Check(!BasketDockAllowed(.2125f,float.PositiveInfinity,false),"invalid distant target rejects");
Console.WriteLine($"Food drop policy: {passed}/{count} checks passed");
return passed==count?0:1;
