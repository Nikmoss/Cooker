using static SeasoningFlowPolicy;
int checks=0,passed=0;
void Check(bool ok,string name){checks++;if(ok)passed++;Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");}
bool Near(float a,float b,float tolerance=.00001f)=>Math.Abs(a-b)<tolerance;
const float conversion=.10f,interval=.08f;
Check((int)SeasoningFlowMode.Normal==0&&Multiplier(default)==1f,"missing serialized mode defaults to original normal");
Check(Select(SeasoningFlowMode.Coarse,false,false,false)==SeasoningFlowMode.Coarse,"no held number retains selected mode");
Check(Select(SeasoningFlowMode.Coarse,true,false,false)==SeasoningFlowMode.Fine,"1 selects fine");
Check(Select(SeasoningFlowMode.Fine,false,true,false)==SeasoningFlowMode.Normal,"2 selects normal");
Check(Select(SeasoningFlowMode.Normal,false,false,true)==SeasoningFlowMode.Coarse,"3 selects coarse");
Check(Select(SeasoningFlowMode.Normal,true,true,true)==SeasoningFlowMode.Fine,"simultaneous input safely selects lower flow");
Check(VisibleSampleChance(SeasoningFlowMode.Normal)==.5f&&Pitch(SeasoningFlowMode.Normal)==1f,
    "normal visual sampling and audio pitch unchanged");
Check(VisibleSampleChance(SeasoningFlowMode.Fine)<.5f&&VisibleSampleChance(SeasoningFlowMode.Coarse)>.5f,
    "fine/coarse produce distinct bounded spray density");
Check(Pitch(SeasoningFlowMode.Fine)<1&&Pitch(SeasoningFlowMode.Coarse)>1,"distinct mode audio feedback");
foreach(var data in new[]{(MixIngredient.Salt,.8f),(MixIngredient.Pepper,.8f),(MixIngredient.Chili,1.6f)})
foreach(int count in new[]{8,24,32})
{
    float previous=Math.Max(0,data.Item2)*interval/count;
    float normal=DosePerRay(data.Item2,interval,count,SeasoningFlowMode.Normal);
    float fine=DosePerRay(data.Item2,interval,count,SeasoningFlowMode.Fine);
    float coarse=DosePerRay(data.Item2,interval,count,SeasoningFlowMode.Coarse);
    Check(BitConverter.SingleToInt32Bits(normal)==BitConverter.SingleToInt32Bits(previous),$"{data.Item1} {count} rays normal bit-exact prior formula");
    Check(Near(fine,normal*.5f)&&Near(coarse,normal*6f),$"{data.Item1} {count} rays direct/vessel dose ratio .5/1/6");
}
Check(Near(NominalGramsPerSecond(.8f,conversion,SeasoningFlowMode.Fine),.04f)&&
    Near(NominalGramsPerSecond(.8f,conversion,SeasoningFlowMode.Normal),.08f)&&
    Near(NominalGramsPerSecond(.8f,conversion,SeasoningFlowMode.Coarse),.48f),"salt and pepper HUD g/s calibration");
Check(Near(NominalGramsPerSecond(1.6f,conversion,SeasoningFlowMode.Coarse),.96f),"chili coarse nominal calibration");
Check(DosePerRay(float.NaN,interval,24,SeasoningFlowMode.Coarse)==0&&DosePerRay(.8f,-1,24,SeasoningFlowMode.Coarse)==0&&
    DosePerRay(.8f,interval,0,SeasoningFlowMode.Coarse)==0,"invalid pulse inputs produce no dose");
foreach(var mode in Enum.GetValues<SeasoningFlowMode>())
foreach(var data in new[]{(MixIngredient.Salt,.8f),(MixIngredient.Pepper,.8f),(MixIngredient.Chili,1.6f)})
{
    // Match the shaker contract: take no more than remaining stock;
    // debit only the exact accepted result of real MixBatch.Receive.
    float requested=DosePerRay(data.Item2,interval,24,mode)*24*conversion;
    float stock=.096f,startingStock=stock;
    var bowl=new MixBatch(10f);bowl.Add(MixIngredient.Water,9.95f);
    float acceptedTotal=0;
    for(int pulse=0;pulse<120;pulse++)
    {
        float offered=Math.Min(stock,requested);
        if(offered<=.001f)continue;
        var payload=new MixBatch();
        payload.Add(data.Item1,offered);
        float accepted=bowl.Receive(payload,offered);
        stock=Math.Max(0,stock-accepted);
        acceptedTotal+=accepted;
    }
    Check(Near(acceptedTotal,bowl[data.Item1])&&Near(startingStock-stock,acceptedTotal),
        $"{data.Item1} {mode} vessel exact accepted mass conservation");
    Check(Near(bowl.Mass,10)&&Near(stock,.046f),$"{data.Item1} {mode} full receiver rejects further dose");
    float directStock=.022f,initial=directStock,directAccepted=0;
    for(int i=0;i<1000;i++)
    {
        // Direct path caps dose by stock, keeps existing area compensation.
        float dose=Math.Min(DosePerRay(data.Item2,interval,24,mode)*1.7f,directStock/conversion);
        directAccepted+=dose*conversion;
        directStock=Math.Max(0,directStock-dose*conversion);
    }
    Check(Near(directStock,0)&&Near(directAccepted,initial),$"{data.Item1} {mode} limited direct stock cannot create extra grams");
}
Console.WriteLine($"Seasoning flow: {passed}/{checks} checks passed");
return passed==checks?0:1;
