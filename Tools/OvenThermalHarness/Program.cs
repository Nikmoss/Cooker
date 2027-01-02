int count=0,passed=0;
void Check(bool ok,string label){count++;if(ok)passed++;Console.WriteLine($"{(ok?"PASS":"FAIL")} {label}");}
bool Near(float a,float b,float tolerance=.03f)=>Math.Abs(a-b)<tolerance;
var oven=new OvenThermalState();
Check(!oven.Powered&&Near(oven.Setpoint,180),"cold off, default setpoint 180");
Check(Near(oven.Air,20)&&Near(oven.Tray,20)&&Near(oven.Casing,20),"all independent actual cold state");
oven.CyclePreset();Check(Near(oven.Setpoint,220),"220 high roast setting");
oven.CyclePreset();Check(Near(oven.Setpoint,100),"100 low drying setting");
oven.CyclePreset();Check(Near(oven.Setpoint,140),"140 moderate setting");
oven.CyclePreset();Check(Near(oven.Setpoint,180),"180 baking setting");
oven.Advance(10,0,0);Check(Near(oven.Air,20)&&Near(oven.Tray,20),"off cold chamber does not heat");
oven.TogglePower();
for(int i=0;i<600;i++)oven.Advance(1f/60f,0,0);
Check(oven.Air>100&&oven.Air<180&&oven.Tray<oven.Air&&oven.Tray>20,"preheat air leads metal tray");
for(int i=0;i<1800;i++)oven.Advance(1f/60f,0,0);
Check(oven.Air>175&&oven.Air<=180&&oven.Tray>145&&oven.Tray<oven.Air,"closed established oven holds actual air / tray");
Check(oven.Casing<70&&oven.Casing>20,"insulated casing not falsely equal to chamber");
float hotAir=oven.Air,hotTray=oven.Tray;
oven.Advance(8,1,1);
Check(oven.Air<hotAir-40,"opening loses real chamber heat");
Check(oven.Tray<hotTray&&oven.Tray>90,"exposed tray retains substantial residual heat");
float openAir=oven.Air,openTray=oven.Tray;
oven.AccountExchange(2200,530,true);
Check(Near(oven.Air,openAir)&&Near(oven.Tray,openTray-1),"open food heat does not drain enclosed chamber");
oven.AccountExchange(-2200,-530,false);
Check(Near(oven.Air,openAir+1)&&Near(oven.Tray,openTray),"hot food returns signed energy");
oven.AccountExchange(2200,1060,false);
Check(Near(oven.Air,openAir)&&Near(oven.Tray,openTray-2),"actual closed load draws separate joules");
float before=oven.Air;
oven.Advance(12,0,0);
Check(oven.Air>before+30&&oven.Air<180,"closed reheating does not teleport to setpoint");
oven.TogglePower();float afterHeat=oven.Air;oven.Advance(10,0,0);
Check(oven.Air<afterHeat&&oven.Air>20&&oven.Tray>20,"off oven and metal cool gradually");
float invalidAir=oven.Air,invalidTray=oven.Tray;
oven.Advance(float.NaN,0,0);oven.AccountExchange(float.NaN,2,false);oven.Advance(-1,1,1);
Check(Near(oven.Air,invalidAir)&&Near(oven.Tray,invalidTray),"invalid dt/heat rejected");
OvenThermalState Sim(int hz)
{
    var t=new OvenThermalState();t.TogglePower();
    for(int i=0;i<40*hz;i++)t.Advance(1f/hz,0,0);
    for(int i=0;i<5*hz;i++)t.Advance(1f/hz,1,1);
    return t;
}
var t30=Sim(30);var t60=Sim(60);var t120=Sim(120);
Check(Near(t30.Air,t120.Air,.1f)&&Near(t60.Air,t120.Air,.1f),"actual air stable across frame rates");
Check(Near(t30.Tray,t120.Tray,.5f)&&Near(t60.Tray,t120.Tray,.5f),"actual tray stable across frame rates");
OvenMotionPolicy.Fractions(0,out float d,out float r);Check(Near(d,0)&&Near(r,0),"closed door and retracted tray");
OvenMotionPolicy.Fractions(.25f,out d,out r);Check(d>0&&d<1&&Near(r,0),"door opens first");
OvenMotionPolicy.Fractions(.72f,out d,out r);Check(Near(d,1)&&r>0&&r<1,"tray extends only through open door");
OvenMotionPolicy.Fractions(1,out d,out r);Check(Near(d,1)&&Near(r,1),"extended accessible tray");
for(int i=0;i<=100;i++)
{
    OvenMotionPolicy.Fractions(i/100f,out d,out r);
    Check(d>=0&&d<=1&&r>=0&&r<=1&&(r<=.00001f||d>=.9999f),$"door/tray safe sequence {i}");
}
bool Fit(float x,float z,float hx,float hz,float bottom,float top)=>OvenMotionPolicy.Fits(x,z,hx,hz,bottom,top,.245f,.195f,.197f,.409f);
Check(Fit(0,0,.125f,.075f,.197f,.277f),"real broad steak fits tray");
Check(Fit(.09f,-.04f,.05f,.06f,.197f,.27f),"real dough portion fits tray");
Check(!Fit(.23f,0,.04f,.04f,.197f,.26f),"overhanging food blocks closure");
Check(!Fit(0,.18f,.04f,.04f,.197f,.26f),"rear/front overhang blocks closure");
Check(!Fit(0,0,.05f,.05f,.197f,.43f),"tall stack blocks aperture");
Check(!Fit(0,0,.05f,.05f,.12f,.25f),"unrelated lower support not tray cargo");
Check(!Fit(float.NaN,0,.05f,.05f,.197f,.25f),"invalid geometry rejected");
Console.WriteLine($"Oven appliance policy: {passed}/{count} checks passed");
return passed==count?0:1;
