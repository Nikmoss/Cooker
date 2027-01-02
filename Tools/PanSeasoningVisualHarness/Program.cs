using static PanSeasoningVisualPolicy;
int count=0,passed=0;
void Check(bool ok,string label)
{
    count++;if(ok)passed++;Console.WriteLine($"{(ok?"PASS":"FAIL")} {label}");
}
MixBatch Make(params (MixIngredient ingredient,float grams)[] items)
{
    var m=new MixBatch(500);
    foreach(var item in items)m.Add(item.ingredient,item.grams);
    return m;
}
foreach(var kind in new[]{MixIngredient.Salt,MixIngredient.Pepper,MixIngredient.Chili})
{
    var deposited=Make((kind,.0064f));
    Check(IsDryOnly(deposited),kind+" dry pulse uses grain art");
    Check(GrainCount(deposited)==3,kind+" tiny pulse is three samples, not a 3cm glossy patch");
    Check(Enumerable.Range(0,GrainCount(deposited)).All(i=>GrainKind(deposited,i)==kind),kind+" samples keep correct ingredient identity");
    deposited.AdvanceCooking(.1f,180,0,true);
    Check(IsDryOnly(deposited)&&Math.Abs(deposited[kind]-.0064f)<1e-6f,kind+" heat does not create liquid or change mass");
    var mixed=Make((kind,.0064f),(MixIngredient.Water,.0001f));
    Check(!IsDryOnly(mixed)&&GrainCount(mixed)==0,kind+" even actual trace water retains ordinary mixture art");
}
var multi=Make((MixIngredient.Salt,.05f),(MixIngredient.Pepper,.003f),(MixIngredient.Chili,.001f));
Check(IsDryOnly(multi),"mixed dry spices only produce grains");
Check(new[]{MixIngredient.Salt,MixIngredient.Pepper,MixIngredient.Chili}.All(
    k=>Enumerable.Range(0,GrainCount(multi)).Select(i=>GrainKind(multi,i)).Contains(k)),
    "every present spice visibly represented, even a trace");
Check(GrainCount(Make((MixIngredient.Salt,150)))==MaxGrains&&MaxGrains*VerticesPerGrain==576,
    "large pile visual complexity bounded to 48 facets/576 vertices per region");
Check(!IsDryOnly(Make())&&!IsDryOnly(null),"empty batch no grain art");
foreach(var kind in Enum.GetValues<MixIngredient>().Where(k=>!IsSeasoning(k)))
{
    Check(!IsDryOnly(Make((MixIngredient.Salt,.2f),(kind,.1f))),kind+" actually mixed keeps ordinary art, not powder");
}
var demoDeposit=Make((MixIngredient.Salt,.2432f/13f));
Check(GrainCount(demoDeposit)==8,"baseline 0.2432g over 13 regions gives roughly eight tiny samples each");
Check(RadiusMeters(0)>=.00070f&&RadiusMeters(1)<=.0015f&&HeightMeters(1)<.001f,
    "individual crystals are millimetre-scale low profile, not foam bubbles");
Check(RadiusMeters(-20)==RadiusMeters(0)&&HeightMeters(20)==HeightMeters(1),"sample dimensions bounded");
var source=Make((MixIngredient.Salt,.2432f));
float before=source.Mass;_ = GrainCount(source);_ = GrainKind(source,0);
Check(Math.Abs(source.Mass-before)<1e-6f,"render policy is read-only");
var target=new MixBatch(20);target.Add(MixIngredient.RenderedFat,12.76234f);
Check(Math.Abs(source.TransferTo(target,.2432f)-.2432f)<1e-6f&&
      Math.Abs(target[MixIngredient.Salt]-.2432f)<1e-6f&&!IsDryOnly(target),
      "real salt plus stirred rendered fat remain ordinary compositional mixture, conserved");
Console.WriteLine($"Pan seasoning visual policy: {passed}/{count} checks passed");
return passed==count?0:1;
