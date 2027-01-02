int passed=0,total=0;
void Check(bool ok,string label){total++;if(ok)passed++;else Console.WriteLine("FAIL: "+label);}
bool Near(float a,float b,float tolerance=.002f)=>Math.Abs(a-b)<tolerance;
var components=Enum.GetValues<MixIngredient>();
// All existing compositional ingredients can pass through each capacity
// without a recipe whitelist. A source may be any nonempty composition.
foreach(var first in components)
foreach(var second in components)
foreach(float capacity in new[]{60f,100f,162f,360f})
{
    var source=new MixBatch(500);
    source.Add(first,47f,31);source.Add(second,53f,72);
    var dest=new MixBatch(capacity);
    dest.Add(MixIngredient.Water,capacity-32f,24);
    var preview=source.Preview(70);
    Check(preview!=null&&Near(source.Mass,100)&&Near(preview.Mass,70),"independent composition preview");
    var old=components.ToDictionary(i=>i,i=>source[i]+dest[i]);
    float accepted=source.TransferTo(dest,85);
    Check(Near(accepted,32)&&Near(dest.Mass,capacity)&&Near(source.Mass,68),$"capacity {capacity} {first}/{second}");
    Check(components.All(i=>Near(source[i]+dest[i],old[i])),"all constituents conserved");
    Check(source.TransferTo(dest,50)==0&&Near(source.Mass,68),"full destination rejects");
}
var a=new MixBatch();a.Add(MixIngredient.White,36,20);a.AccountShell(4);
var b=new MixBatch();Check(Near(a.TransferTo(b,18),18)&&Near(b[MixIngredient.White],18)&&Near(a.ShellWaste+b.ShellWaste,4),"separate fraction and shell ledger");
foreach(var i in new[]{MixIngredient.White,MixIngredient.Yolk})
{
    var batch=new MixBatch();batch.Add(i,36);
    for(int k=0;k<600;k++)batch.AdvanceCooking(.1f,145,0,true);
    Check(batch.CookProgress>.8f&&batch.CookBrowning>0&&batch.Temperature>70,$"standalone {i} heats and sets");
    var other=new MixBatch();batch.TransferTo(other,18);
    Check(other.CookProgress>.8f&&other.CookBrowning>0&&other.Temperature>70&&Near(other.Mass,18),"cooked transfer keeps state");
}
var batter=new MixBatch();batter.Add(MixIngredient.Flour,100);batter.Add(MixIngredient.Water,120);
for(int k=0;k<100;k++)batter.Advance(.1f,1);
Check(batter.Result==MixResult.Batter,"existing batter recognized");
for(int k=0;k<600;k++)batter.AdvanceCooking(.1f,120,.5f,true);
Check(batter.CookProgress>.8f&&batter.EvaporatedWater>0&&Near(batter.Mass+batter.EvaporatedWater,220,.02f),"heated batter water loss tracked");
var odd=new MixBatch();odd.Add(MixIngredient.Milk,50);odd.Add(MixIngredient.Pepper,3);odd.Add(MixIngredient.Crumbs,15);odd.Add(MixIngredient.Yolk,18);
Check(odd.Result==MixResult.Unmixed,"non-recipe combination remains valid");
for(int k=0;k<600;k++)odd.AdvanceCooking(.1f,130,.4f,true);
Check(odd.CookProgress>.8f&&odd.CookBrowning>0,"non-recipe cooks");
var sugar=new MixBatch();sugar.Add(MixIngredient.Sugar,70);
for(int k=0;k<600;k++)sugar.AdvanceCooking(.1f,180,0,true);
Check(sugar.CookProgress>.8f&&sugar.CookBrowning>0,"plain sugar caramel proxy");
Check(sugar.TransferTo(sugar,5)==0&&Near(sugar.Mass,70),"self transfer blocked");
Check(sugar.Receive(odd,float.NaN)==0,"invalid request blocked");
// Same proportional batch protocol as plating spoon: finished mayo from
// actual measured yolk, lemon, salt and gradually emulsified oil. Serving
// and drawing a visible shape must never mutate its composition or taste.
var mayo=new MixBatch();mayo.Add(MixIngredient.Yolk,18);mayo.Add(MixIngredient.Acid,6);mayo.Add(MixIngredient.Salt,.8f);
for(int i=0;i<6;i++) {mayo.Add(MixIngredient.Oil,10);for(int k=0;k<78;k++)mayo.Advance(1f/60,1.9f);}
for(int k=0;k<360;k++)mayo.Advance(1f/60,1.9f);
Check(mayo.Result==MixResult.Mayonnaise,"actual salted mayonnaise recognized");
var before=components.ToDictionary(i=>i,i=>mayo[i]);
var spoon=new MixBatch(20);Check(Near(mayo.TransferTo(spoon,80),20)&&Near(spoon.Mass,20),"spoon exact bounded capacity");
Check(spoon.Result==MixResult.Mayonnaise&&Near(spoon.Emulsion,mayo.Emulsion),"spoon preserves emulsification");
var served=spoon.Take(20);Check(served!=null&&Near(served.Mass,20)&&spoon.Mass==0,"one physical serving consumes spoonful");
Check(served.Result==MixResult.Mayonnaise,"served mayonnaise retains identity");
Check(Near(served.TransferTo(spoon,7),7)&&Near(served.Mass,13)&&Near(spoon.Mass,7),"scoop back from plate conserves actual mass");
Check(components.All(i=>Near(mayo[i]+served[i]+spoon[i],before[i])),"spoon serving and recovery preserves every constituent");
Check(Near(spoon.TransferTo(mayo,7),7)&&spoon.Mass==0,"return plating spoon to bowl");
Check(components.All(i=>Near(mayo[i]+served[i],before[i])),"repeat sauce handling conservative");
Console.WriteLine($"Vessel model: {passed}/{total} checks passed");
return passed==total?0:1;
