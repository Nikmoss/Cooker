using System;
static class Program
{
    static int checks,failures;
    static void Check(bool success,string label)
    {checks++;if(!success){failures++;Console.WriteLine("FAIL "+label);}}
    static void Near(float a,float b,float tol,string label)=>Check(Math.Abs(a-b)<tol,$"{label}: {a} versus {b}");
    static MixBatch Bowl(params (MixIngredient,float)[] items)
    {
        var b=new MixBatch();
        foreach(var item in items)b.Add(item.Item1,item.Item2);
        return b;
    }
    static void Run(MixBatch b,float seconds,float speed=1,float heat=20,bool heating=false,int fps=60)
    {
        int n=(int)(seconds*fps);
        for(int i=0;i<n;i++)b.Advance(1f/fps,speed,heat,heating);
    }
    static MixBatch Meringue()=>Bowl((MixIngredient.White,36),(MixIngredient.Sugar,45));
    static MixBatch Dough()=>Bowl((MixIngredient.Flour,100),(MixIngredient.Water,62));
    static MixBatch Custard()=>Bowl((MixIngredient.Yolk,18),(MixIngredient.Milk,120),(MixIngredient.Sugar,20));
    static MixBatch Base()=>Bowl((MixIngredient.Yolk,18),(MixIngredient.Acid,6));
    static MixBatch Mayo(int fps)
    {
        var b=Base();
        for(int i=0;i<6;i++){b.Add(MixIngredient.Oil,10);Run(b,1.3f,1.9f,fps:fps);}
        Run(b,6,1.9f,fps:fps);return b;
    }
    static MixBatch WholeEggBase()=>Bowl((MixIngredient.White,36),(MixIngredient.Yolk,18),(MixIngredient.Acid,6.08f),(MixIngredient.Salt,.8f));
    static MixBatch WholeEggMayo(int fps)
    {
        var b=WholeEggBase();
        for(int i=0;i<6;i++){b.Add(MixIngredient.Oil,10.08f);Run(b,1.3f,1.9f,fps:fps);}
        Run(b,6,1.9f,fps:fps);return b;
    }
    static MixBatch Hollandaise()
    {
        var b=Base();Run(b,5f,1,69,true);
        for(int i=0;i<4;i++){b.Add(MixIngredient.Butter,10);Run(b,3f,1,69,true);}
        Run(b,18,1,69,true);return b;
    }
    static int Main()
    {
        var b=Bowl((MixIngredient.Flour,100));
        Near(b.Add(MixIngredient.Milk,400),260,.001f,"capacity accepted");
        Near(b.Mass,MixBatch.Capacity,.001f,"capacity mass");
        Near(b.Add(MixIngredient.Sugar,100),0,.001f,"overfill reject");
        Near(b.Add(MixIngredient.Sugar,float.NaN),0,.001f,"nonfinite mass reject");
        Near(b.Add((MixIngredient)999,3),0,.001f,"invalid ingredient reject");
        var p=b.Take(90);
        Near(p.Mass,90,.001f,"extracted mass");
        Near(b.Mass+p.Mass,360,.001f,"total conservation");
        Near(b[MixIngredient.Flour]+p[MixIngredient.Flour],100,.001f,"flour conservation");
        Near(b[MixIngredient.Milk]+p[MixIngredient.Milk],260,.001f,"milk conservation");
        Check(b.Take(-1)==null,"negative removal reject");
        b=Base();b.AccountShell(6);p=b.Take(12);
        Near(p.ShellWaste+b.ShellWaste,6,.001f,"shell waste conserved");
        Near(p[MixIngredient.Yolk]+b[MixIngredient.Yolk],18,.001f,"yolk conserved");
        b.Take(b.Mass);Near(b.ShellWaste,0,.001f,"empty resets shell waste");
        b=Meringue();Check(b.Candidate==MixResult.Meringue,"correct meringue ratio");
        Run(b,10,0);Check(!b.Finished,"rest never whisks");
        Run(b,20);Check(b.Result==MixResult.Meringue,"manual meringue");
        b.Add(MixIngredient.Yolk,1);Check(!b.Finished,"one gram yolk contaminates foam");
        Run(b,25);Check(!b.Finished,"contaminated foam not meringue");
        b=Meringue();b.Add(MixIngredient.Oil,1);Run(b,30,2);Check(!b.Finished,"fat contamination");
        b=Dough();Run(b,15);Check(b.Result==MixResult.Dough,"hydrated kneaded dough");
        p=b.Take(70);Near(p.Mass,70,.001f,"dough portion mass");Check(b.Result==MixResult.Dough,"remaining dough retains kneading");
        Near(p[MixIngredient.Water]+b[MixIngredient.Water],62,.001f,"dough water conserved");
        b=Dough();b.Add(MixIngredient.Water,100);Run(b,30,2);
        Check(b.Result==MixResult.Batter,"higher hydration creates batter, never dough");
        b=Bowl((MixIngredient.Flour,80),(MixIngredient.Water,200));Run(b,30,2);
        Check(!b.Finished,"excess water beyond batter ratio rejected");
        b=Bowl((MixIngredient.Flour,100),(MixIngredient.Milk,70));Run(b,15);
        Check(b.Result==MixResult.Dough,"milk hydrates flour");
        b=Mayo(60);Console.WriteLine($"Mayo {b.Result} {b.Progress:0.00}, loose {b.LooseFat:0.00}");
        Check(b.Result==MixResult.Mayonnaise,"incremental oil mayo");
        // Whole-egg recipe from actual user playtest: white and yolk,
        // lemon and salt, gradual oil while whisking. No ingredient disappears.
        b=WholeEggMayo(60);
        Console.WriteLine($"Whole egg mayo {b.Result} {b.Progress:0.00}, loose {b.LooseFat:0.00}");
        Check(b.Result==MixResult.Mayonnaise,"actual whole egg + lemon + oil + salt emulsifies");
        Near(b.Mass,121.36f,.001f,"whole-egg mayo total physical mass");
        p=b.Take(40);
        Check(p.Result==MixResult.Mayonnaise&&b.Result==MixResult.Mayonnaise,"whole mayonnaise retains work in both portions");
        Near(b[MixIngredient.White]+p[MixIngredient.White],36,.001f,"whole white conserved");
        Near(b[MixIngredient.Yolk]+p[MixIngredient.Yolk],18,.001f,"whole yolk conserved");
        Near(b[MixIngredient.Oil]+p[MixIngredient.Oil],60.48f,.001f,"whole oil conserved");
        Near(b[MixIngredient.Acid]+p[MixIngredient.Acid],6.08f,.001f,"whole lemon conserved");
        Near(b[MixIngredient.Salt]+p[MixIngredient.Salt],.8f,.001f,"whole salt conserved");
        var wholeDump=WholeEggBase();wholeDump.Add(MixIngredient.Oil,60.48f);
        Run(wholeDump,25,0);
        Check(wholeDump.Result==MixResult.Split,"whole-egg oil dumped unattended splits just as yolk-only");
        b=WholeEggBase();b.Add(MixIngredient.Oil,60.48f);Run(b,20,1);
        Check(b.Result==MixResult.Mayonnaise,"prompt active whisking also rescues whole-oil addition");
        b=WholeEggBase();b.Add(MixIngredient.Oil,45);Run(b,30,1);
        Check(b.Candidate!=MixResult.Mayonnaise,"whole egg too little oil stays distinct");
        b=WholeEggBase();b.Add(MixIngredient.Oil,220);Run(b,30,1);
        Check(b.Result!=MixResult.Mayonnaise,"whole egg excessive oil does not yield finished mayo");
        b=Bowl((MixIngredient.White,54),(MixIngredient.Yolk,18),(MixIngredient.Acid,6),(MixIngredient.Oil,72));Run(b,25,1);
        Check(b.Result!=MixResult.Mayonnaise,"unbalanced white/yolk ratio rejected");
        b=Bowl((MixIngredient.White,36),(MixIngredient.Oil,60),(MixIngredient.Acid,6));Run(b,25,1);
        Check(b.Result!=MixResult.Mayonnaise,"white/oil/lemon without yolk not mayo");
        b=Bowl((MixIngredient.White,36),(MixIngredient.Yolk,18),(MixIngredient.Oil,60));Run(b,25,1);
        Check(b.Result!=MixResult.Mayonnaise,"whole egg without acid not stable mayo");
        b=WholeEggBase();b.Add(MixIngredient.Butter,60);Run(b,40,1,69,true);
        Check(b.Result!=MixResult.Hollandaise&&b.Result!=MixResult.Mayonnaise,"warm whole egg butter not either emulsion recipe");
        b=WholeEggBase();b.Add(MixIngredient.Oil,60.48f,90);Run(b,30,1,70,true);
        Check(b.Result!=MixResult.Mayonnaise,"hot whole egg oil cannot establish cold mayo");
        var skipped=Base();skipped.Add(MixIngredient.Oil,60);Run(skipped,25,0);
        Check(skipped.Result==MixResult.Split,"dumped unattended oil splits");
        b=Bowl((MixIngredient.Yolk,18),(MixIngredient.Oil,60));Run(b,30,2);Check(!b.Finished,"no acid no stable mayo");
        b=Hollandaise();Console.WriteLine($"Hollandaise {b.Result} {b.Progress:0.00}, {b.Temperature:0.0}C, loose {b.LooseFat:0.00}");
        Check(b.Result==MixResult.Hollandaise,"butter and controlled heat hollandaise");
        b=Base();b.Add(MixIngredient.Butter,40);Run(b,30,1);
        Check(b.Result!=MixResult.Hollandaise,"cold butter cannot make hollandaise");
        b=Hollandaise();Run(b,20,1,100,true);Check(b.Result==MixResult.Curdled||b.Result==MixResult.Split,"high heat hollandaise fails");
        b=Custard();Run(b,60,1,82,true);
        Console.WriteLine($"Custard {b.Result} {b.Progress:0.00}, {b.Temperature:0.0}C");
        Check(b.Result==MixResult.Custard,"gentle custard thickens");
        b=Custard();Run(b,60,1);Check(!b.Finished,"cold custard does not thicken");
        b=Custard();Run(b,60,1,100,true);Check(b.Result==MixResult.Curdled,"overheat custard");
        b=Custard();b.Add(MixIngredient.Acid,8);Run(b,50,1,82,true);Check(!b.Finished,"acid not custard recipe");
        b=Bowl((MixIngredient.White,36),(MixIngredient.Yolk,18));Run(b,6);Check(b.Result==MixResult.BeatenEgg,"plain egg");
        foreach(int fps in new[]{30,60,120})
        {
            b=Meringue();Run(b,18,1,fps:fps);Check(b.Result==MixResult.Meringue,$"meringue {fps} fps");
            b=Mayo(fps);Check(b.Result==MixResult.Mayonnaise,$"mayo {fps} fps");
            b=WholeEggMayo(fps);Check(b.Result==MixResult.Mayonnaise,$"whole-egg mayo {fps} fps");
            b=Custard();Run(b,40,1,82,true,fps);
            Check(b.Result==MixResult.Custard,$"custard {fps} fps");
        }
        Console.WriteLine($"{checks-failures}/{checks} checks passed");
        return failures==0?0:1;
    }
}
