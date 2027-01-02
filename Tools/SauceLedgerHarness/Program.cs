using UnityEngine;
int count=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);count++;}
bool Near(double a,double b,double e=.0001)=>Math.Abs(a-b)<e;
bool Same(TasteLoad a,TasteLoad b,double e=.0001)=>TasteModel.Axes.All(axis=>Near(a[axis],b[axis],e));
var load=new TasteLoad(sweet:10,sour:3,salty:1,bitter:2,umami:17,chiliHeat:4,richness:5);
var aroma=new FlavorLedger();aroma.Add("garlic",load,7);aroma.Add("parsley",load.Scale(.5),3);Check(Near(aroma.Basis,10)&&Same(aroma.Total,load.Scale(1.5)),"source provenance and actual extensive load");
var preview=aroma.Preview(.3);preview.Add("other",load,1);Check(!aroma.Sources.Contains("other")&&Same(aroma.Total,load.Scale(1.5)),"preview isolated from original");
var moved=aroma.Take(.3);Check(Near(aroma.Basis+moved.Basis,10)&&Same(aroma.Total+moved.Total,load.Scale(1.5)),"exact flavor debit without food mass");
var merge=new FlavorLedger();merge.Receive(moved);merge.Receive(aroma);Check(Same(merge.Total,load.Scale(1.5))&&Near(merge.BasisOf("garlic"),7),"merge retains stable source");
Check(merge.Describe().Contains("Garlic")&&merge.Describe().Contains("Parsley"),"readable source provenance labels are based on actual retained ledger");
var rng=new Random(731);
for(int i=0;i<200;i++)
{
    var s=new FlavorLedger();s.Add("a",load,8);s.Add("b",load.Scale(.25),2);double f=rng.NextDouble();
    var a=s.Take(f);var b=s.Take(1-f);var c=new FlavorLedger();c.Receive(a);c.Receive(s);c.Receive(b);
    Check(Same(c.Total,load.Scale(1.25))&&Near(c.Basis,10),"multi-source split/recombine all seven axes");
}
var carrier=new MixBatch(100);carrier.Add(MixIngredient.Oil,80);carrier.ExtraFlavor.Add("garlic",load,5);
var cup=new MixBatch(20);var before=carrier.ExtraFlavor.Total;Check(Near(carrier.TransferTo(cup,40),20),"actual spoon capacity limits flavor-bearing transfer");
Check(Near(carrier.Mass+cup.Mass,80)&&Same(carrier.ExtraFlavor.Total+cup.ExtraFlavor.Total,before),"native-like carrier mass and load conserved");
Check(Near(cup.ExtraFlavor.BasisOf("garlic"),1.25)&&Same(cup.ExtraFlavor.Total,load.Scale(.25)),"exact accepted mass fraction controls flavor");
Check(carrier.TransferTo(cup,10)==0&&Same(carrier.ExtraFlavor.Total,load.Scale(.75)),"full receiver retains source flavor");
var taste=TasteMix.Snapshot(cup);Check(Near(taste.Grams,20)&&Same(taste.Load,TasteMix.PerGram(MixIngredient.Oil).Scale(20)+cup.ExtraFlavor.Total),"actual carrier taste includes extra once with no phantom food mass");
var diluted=new MixBatch(100);diluted.Receive(cup,cup.Mass);double beforeIntensity=TasteMix.Snapshot(diluted).Intensity(TasteAxis.Umami);
diluted.Add(MixIngredient.Water,40);Check(TasteMix.Snapshot(diluted).Intensity(TasteAxis.Umami)<beforeIntensity&&Same(diluted.ExtraFlavor.Total,cup.ExtraFlavor.Total),"adding neutral mass dilutes flavor but doesn't erase it");
var tiny=new MixBatch(100);tiny.Add(MixIngredient.Water,10);tiny.ExtraFlavor.Add("residue",load,10);var almost=new MixBatch(9.9995f);tiny.TransferTo(almost,10);
Check(tiny.Mass<=.001&&tiny.ExtraFlavor.IsEmpty&&Same(almost.ExtraFlavor.Total,load),"legacy sub-milligram mass clearing never leaves/loses flavor");
Check((int)MixIngredient.Chili==13&&(int)MixIngredient.SolubleSolids==14&&MixBatch.IngredientCount==15,"legacy IDs unchanged; generic soluble carrier appended");
Check(FlavorLedger.Units(TasteMix.PerGram(MixIngredient.SolubleSolids))==0,"soluble mass itself has no fabricated taste");
var stockProfile=new LiquidBlendProfile{stableId="stock",displayName="Stock",supplyGrams=260,temperature=20,gramsPerSecond=45,
    constituents=new[]{new LiquidBlendProfile.Constituent{ingredient=MixIngredient.Water,fraction=.92f},new LiquidBlendProfile.Constituent{ingredient=MixIngredient.SolubleSolids,fraction=.08f}},
    tastePerGram=new TasteFlavorCoefficients{umami=2.8f,salty=.75f}};
Check(stockProfile.TryCreate(out var supply)&&Near(supply.Mass,260,.001)&&Near(supply[MixIngredient.Water],239.2,.001)&&Near(supply[MixIngredient.SolubleSolids],20.8,.001),"data-authored finite stock creates only actual water and dissolved solids");
Check(Near(supply.ExtraFlavor.BasisOf("stock"),260)&&Near(supply.ExtraFlavor.Total.Umami,2.8*260,.001),"authored stock taste load once");
var pan=new MixBatch(300);Check(Near(supply.TransferTo(pan,100),100,.001)&&Near(supply.Mass+pan.Mass,260,.002),"stock finite physical carrier transfer");
var initialFlavor=pan.ExtraFlavor.Total;float initialSolids=pan[MixIngredient.SolubleSolids];float initialMass=pan.Mass;
float initialOpacity=PanLiquidFilmPolicy.Opacity(pan);Check(PanLiquidFilmPolicy.IsFilm(pan)&&pan.SauceViscosity<.25,"dilute stock actual film");
Check(pan.ReductionWaterRequest(.1f,190)==0&&pan.Mass==initialMass,"cold stock cannot evaporate despite hot target");
for(int i=0;i<4000&&pan.Mass>34f;i++)
{
    pan.AdvanceCooking(.1f,155,1,true);
    float asked=pan.ReductionWaterRequest(.1f,155);
    pan.EvaporateSauceWater(asked*.65f); // finite external heater pays only this amount
    pan.AdvanceSauceScorch(.1f,155,1);
}
Check(pan.Mass<35&&Near(pan.Mass+pan.EvaporatedWater,initialMass,.003)&&Near(pan[MixIngredient.SolubleSolids],initialSolids,.001),"reduction evaporates only actually accepted water, keeps real solids");
Check(Same(pan.ExtraFlavor.Total,initialFlavor)&&pan.SauceViscosity>.6f,"concentration increases viscosity without adding or losing flavor");
Check(!PanLiquidFilmPolicy.IsFilm(pan)&&PanLiquidFilmPolicy.Opacity(pan)>initialOpacity,"concentration changes generic visible liquid film response");
Check(TasteMix.Snapshot(pan).Intensity(TasteAxis.Umami)>TasteMix.Snapshot(supply).Intensity(TasteAxis.Umami),"actual reduction concentrates flavor intensity");
var spoon=new MixBatch(20);var sauceBefore=pan.ExtraFlavor.Total;float massBefore=pan.Mass;pan.TransferTo(spoon,12);
Check(Near(pan.Mass+spoon.Mass,massBefore,.002)&&Same(pan.ExtraFlavor.Total+spoon.ExtraFlavor.Total,sauceBefore),"reduced sauce real spoon portion keeps grams and extensive taste");
var plated=spoon.Take(12);Check(Near(TasteMix.Snapshot(plated).Grams,12,.002)&&spoon.ExtraFlavor.IsEmpty,"served reduction is actual physically massed taste portion");
for(int i=0;i<1000;i++){pan.AdvanceCooking(.1f,200,0,true);pan.EvaporateSauceWater(pan.ReductionWaterRequest(.1f,200));pan.AdvanceSauceScorch(.1f,200,0);}
Check(pan.CookBrowning>=1.15f&&TasteMix.Snapshot(pan).Load.Bitter>0,"overreduced hot contact produces actual scorch/bitterness");
Check(pan.Mass>=pan[MixIngredient.SolubleSolids]-.001,"scorched solids never disappear as water");
// Actual historical contact ledger: exported fond is only the newly made
// load; the real food loses exactly what the pan receives.
var cook=new TasteCookingLedger();double grams=100;float savory=.7f;
var full= cook.At(0,grams,.8f,savory);var fond=cook.ExtractFond(0,grams,.4f,.8f,savory,.3f);
Check(fond.Umami>0&&Same(cook.At(0,grams,.8f,savory)+fond,full),"new browned fond transfers exact food load");
Check(FlavorLedger.Units(cook.ExtractFond(0,grams,.4f,.8f,savory,.3f))==0,"same contact interval cannot create fond again");
Check(FlavorLedger.Units(cook.ExtractFond(0,grams,.8f,.8f,savory,.3f))==0,"no new browning yields no fond");
var generated=cook.At(0,grams,1.3f,savory);var nextFond=cook.ExtractFond(0,grams,.8f,1.3f,savory,.3f);
Check(nextFond.Bitter>0&&Same(cook.At(0,grams,1.3f,savory)+nextFond,generated),"scorched new contact carries real bitter residue");
var residue=new FlavorLedger();residue.Add("fond:steak",fond);var lifted=residue.Take(.5);var liquid=new MixBatch(80);liquid.Add(MixIngredient.Water,40);liquid.ExtraFlavor.Receive(lifted);
Check(Near(liquid.Mass,40)&&Same(residue.Total+liquid.ExtraFlavor.Total,fond),"deglazing moves actual fond flavor into real liquid without grams");
// Fond tint is bounded, derived only from actual deposited cooking load,
 // and concentration survives proportional ingredient movement.
Check(liquid.ExtraFlavor.FondTint(liquid.Mass)>0,"true fond produces visible dissolved tint");
Check(new FlavorLedger().FondTint(40)==0&&merge.FondTint(40)==0,"plain water and aroma alone do not gain fond tint");
float tint=liquid.ExtraFlavor.FondTint(liquid.Mass);var sample=liquid.Preview(10);
Check(Near(sample.ExtraFlavor.FondTint(sample.Mass),tint),"fond tint follows actual proportional scooping");
sample.Add(MixIngredient.Water,10);Check(sample.ExtraFlavor.FondTint(sample.Mass)<tint,"diluting fond reduces visible tint");
Check(liquid.ExtraFlavor.FondTint(.002f)<=.78f&&Same(liquid.ExtraFlavor.Total,lifted.Total),"bounded visual tint never mutates flavor");
Console.WriteLine($"Sauce ledger: {count}/{count} checks passed; stock reduction {initialMass:0.0}g to {massBefore:0.0}g, viscosity {plated.SauceViscosity:0.00}, scorched {pan.CookBrowning:0.00}.");
