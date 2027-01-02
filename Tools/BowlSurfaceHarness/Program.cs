int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
float old=BowlSurfacePolicy.Bottom;
for(int i=0;i<=100;i++){
 float f=i/100f,h=BowlSurfacePolicy.Level(f);
 Check(h>=old && h>=BowlSurfacePolicy.Bottom && h<=BowlSurfacePolicy.Top,"Monotonic level "+i);
 Check(Math.Abs(BowlSurfacePolicy.Volume(h)/BowlSurfacePolicy.Volume(BowlSurfacePolicy.Top)-f)<.00002f,"Volume inversion "+i);
 old=h;
 for(int k=-10;k<=10;k++) {
 float y=BowlSurfacePolicy.LimitHeight(h,k*.01f);
 Check(y>=BowlSurfacePolicy.Bottom&&y<=.46f,"Interior bounds");
 Check(BowlSurfacePolicy.Radius(y)>=.27f&&BowlSurfacePolicy.Radius(y)<=.462f,"Wall fit");
 }
}
foreach(var ingredient in Enum.GetValues<MixIngredient>()) {
 var b=new MixBatch();float last=0;
 for(int i=0;i<=30;i++) {
 b.Add(ingredient,10);
 float f=BowlSurfacePolicy.FillFraction(b);
 Check(f>=last&&f<=1f,"Mass increases level");
 Check(Math.Abs(b.Mass-10*(i+1))<.001f,"No mass changes");
 last=f;
 }
 var taken=b.Take(50);
 Check(taken!=null&&Math.Abs(taken.Mass-50)<.001f,"Extraction conserved");
 Check(BowlSurfacePolicy.FillFraction(b)<=last,"Extraction cannot raise surface");
}
var acid=new MixBatch();acid.Add(MixIngredient.Acid,6);
Check(BowlSurfacePolicy.Level(BowlSurfacePolicy.FillFraction(acid))<-.26f,"6g lemon is a shallow film");
var oil=new MixBatch();oil.Add(MixIngredient.Oil,60);
var water=new MixBatch();water.Add(MixIngredient.Water,60);
Check(BowlSurfacePolicy.FillFraction(oil)>BowlSurfacePolicy.FillFraction(water),"Lower density oil occupies more");
Check(BowlSurfacePolicy.Wave(.1f,3,1,1)==0,"Ripple lifetime bounded");
for(int i=0;i<100;i++){
 float d=i*.005f,age=i*.025f;
 float w=BowlSurfacePolicy.Wave(d,age,.07f,.9f);
 Check(float.IsFinite(w)&&Math.Abs(w)<=.07f,"Ripple bounded");
 Check(Math.Abs(BowlSurfacePolicy.Wave(d,age,.07f,0f))<.000001f,"Thick immobile mixture resists waves");
}
// Fluid pan presentation stays bounded within the authoritative footprint.
MixBatch Batch(params (MixIngredient ingredient,float grams)[] ingredients) {
 var b=new MixBatch();foreach(var pair in ingredients)b.Add(pair.ingredient,pair.grams);return b;
}
foreach(var ingredient in new[]{MixIngredient.Acid,MixIngredient.Water,MixIngredient.Oil,MixIngredient.Milk,MixIngredient.White,MixIngredient.RenderedFat}) {
 var b=Batch((ingredient,16.32f));
 Check(PanLiquidFilmPolicy.IsFilm(b),"Expected film "+ingredient);
 float opacity=PanLiquidFilmPolicy.Opacity(b);
 Check(opacity>0f&&opacity<=1f,"Valid opacity "+ingredient);
 Check(Math.Abs(b.Mass-16.32f)<.001f,"No mass changes "+ingredient);
}
Check(PanLiquidFilmPolicy.IsFilm(Batch((MixIngredient.Acid,8),(MixIngredient.Water,40),(MixIngredient.Sugar,12))),"Lemon syrup thin");
Check(PanLiquidFilmPolicy.IsFilm(Batch((MixIngredient.Acid,8),(MixIngredient.Oil,35))),"Oil blend thin");
Check(!PanLiquidFilmPolicy.IsFilm(Batch((MixIngredient.Sugar,15))),"Dry sugar no film");
Check(!PanLiquidFilmPolicy.IsFilm(Batch((MixIngredient.Butter,15))),"Cold butter no film");
Check(!PanLiquidFilmPolicy.IsFilm(Batch((MixIngredient.Flour,25),(MixIngredient.Water,30))),"Batter no film");
Check(!PanLiquidFilmPolicy.IsFilm(Batch((MixIngredient.Water,5),(MixIngredient.Sugar,30))),"Dense syrup no film");
Check(PanLiquidFilmPolicy.Opacity(Batch((MixIngredient.Milk,20)))>.95f,"Milk opaque");
Check(PanLiquidFilmPolicy.Opacity(Batch((MixIngredient.Water,20)))<.40f,"Water translucent");
Check(PanLiquidFilmPolicy.Opacity(Batch((MixIngredient.Acid,20)))<.30f,"Lemon thin wet coating");
Check(PanLiquidFilmPolicy.Opacity(Batch((MixIngredient.Water,20)))<.20f,"Water clear");
Check(PanLiquidFilmPolicy.Opacity(Batch((MixIngredient.Oil,20)))>PanLiquidFilmPolicy.Opacity(Batch((MixIngredient.Acid,20))),"Oil more tinted than lemon");
Check(PanLiquidFilmPolicy.EdgeOpacity(0)==1f&&PanLiquidFilmPolicy.EdgeOpacity(1)==0f,"Optical edge fades to transparent");
for(int k=0;k<100;k++)Check(PanLiquidFilmPolicy.EdgeOpacity(k*.01f)>=PanLiquidFilmPolicy.EdgeOpacity((k+1)*.01f),"Monotonic contact-line opacity");
Check(PanLiquidFilmPolicy.Profile(0)==1f&&PanLiquidFilmPolicy.Profile(1)==0f,"Tapered contact line");
foreach(float fps in new[]{30f,60f,120f}) {
 float r=PanLiquidFilmPolicy.AdvanceRadius(0,.15f,1,0),previous=r;
 Check(r<.15f&&r>.10f,"Initially localized");
 for(int k=0;k<fps;k++){
 r=PanLiquidFilmPolicy.AdvanceRadius(r,.15f,1,1/fps);
 Check(r>=previous&&r<=.15f,"Spread bounded");
 previous=r;
 }
 Check(r>.149f,"Settles within 1s");
 Check(PanLiquidFilmPolicy.AdvanceRadius(r,.07f,1,1/fps)==.07f,"Withdrawal stays inside authority");
}
float liters=PanLiquidFilmPolicy.LitersEquivalent(Batch((MixIngredient.Acid,16.32f)));
Check(Math.Abs(liters-.01632f)<.000001f,"Lemon real approximate volume");
foreach(float area in new[]{.001f,.002f,.004f,.008f}) {
 float depth=PanLiquidFilmPolicy.DepthMeters(liters,area,.05f);
 Check(Math.Abs(depth*area-liters*.001f)<.00000001f,"Projected volume preserved");
 Check(depth<=.05f,"Below cap");
}
Console.WriteLine($"{passed}/{passed+failed} passed");return failed>0?1:0;
