using System;
using System.Collections.Generic;

// Extensive flavor units with source provenance, not edible ingredient grams.
// A carrier's real mass lives in MixBatch/Pan/FoodState; this independent
// ledger only moves retained flavor. Preview is a deep independent copy.
public sealed class FlavorLedger
{
    readonly struct Entry
    {
        public readonly TasteLoad Load;
        public readonly double Basis;
        public Entry(TasteLoad load,double basis){Load=load;Basis=basis;}
        public Entry Scale(double f)=>new Entry(Load.Scale(f),Basis*f);
    }
    Dictionary<string,Entry> entries;
    public bool IsEmpty=>entries==null||entries.Count==0;
    public IEnumerable<string> Sources=>entries!=null?(IEnumerable<string>)entries.Keys:Array.Empty<string>();
    public TasteLoad Total
    {
        get{TasteLoad result=default;if(entries!=null)foreach(var e in entries.Values)result+=e.Load;return result;}
    }
    // Provenance source-equivalent grams, not mass in the destination.
    public double Basis
    {
        get{double result=0;if(entries!=null)foreach(var e in entries.Values)result+=e.Basis;return result;}
    }
    public TasteLoad LoadOf(string id)=>id!=null&&entries!=null&&entries.TryGetValue(id,out var e)?e.Load:default;
    public double BasisOf(string id)=>id!=null&&entries!=null&&entries.TryGetValue(id,out var e)?e.Basis:0;
    public static double Units(TasteLoad load)=>load.Sweet+load.Sour+load.Salty+load.Bitter+load.Umami+load.ChiliHeat+load.Richness;
    static double Fraction(double f)=>double.IsNaN(f)||double.IsInfinity(f)?0:Math.Max(0,Math.Min(1,f));
    public void Add(string id,TasteLoad load,double basis=0)
    {
        if(string.IsNullOrWhiteSpace(id)||double.IsNaN(basis)||double.IsInfinity(basis)||basis<0||
            (basis==0&&Units(load)==0))return;
        entries??=new Dictionary<string,Entry>(StringComparer.Ordinal);
        entries.TryGetValue(id,out var old);
        entries[id]=new Entry(old.Load+load,old.Basis+basis);
    }
    public void Receive(FlavorLedger ledger)
    {
        if(ledger==null||ledger.IsEmpty||ReferenceEquals(ledger,this))return;
        foreach(var row in ledger.entries)Add(row.Key,row.Value.Load,row.Value.Basis);
    }
    public FlavorLedger Preview(double fraction)
    {
        var result=new FlavorLedger();double f=Fraction(fraction);
        if(f<=0||IsEmpty)return result;
        foreach(var row in entries){var e=row.Value.Scale(f);result.Add(row.Key,e.Load,e.Basis);}
        return result;
    }
    public FlavorLedger Take(double fraction)
    {
        double f=Fraction(fraction);var transferred=Preview(f);
        if(IsEmpty)return transferred;
        if(f>=1){entries.Clear();return transferred;}
        if(f<=0)return transferred;
        foreach(var key in new List<string>(entries.Keys))entries[key]=entries[key].Scale(1-f);
        return transferred;
    }
    public FlavorLedger PreviewFraction(float fraction)=>Preview(fraction);
    public FlavorLedger TakeFraction(float fraction)=>Take(fraction);
    public string Describe(int maxSources=3)
    {
        if(IsEmpty||maxSources<=0)return "";
        var ordered=new List<string>(entries.Keys);
        ordered.Sort((a,b)=>{int strength=Units(entries[b].Load).CompareTo(Units(entries[a].Load));
            return strength!=0?strength:string.CompareOrdinal(a,b);});
        var labels=new List<string>();
        foreach(string id in ordered)
        {
            string label=id.StartsWith("fond",StringComparison.OrdinalIgnoreCase)?"Fond":id;
            if(label.StartsWith("aroma:",StringComparison.OrdinalIgnoreCase))label=label.Substring(6);
            label=label.Replace('-', ' ').Replace('_',' ').Replace(':',' ');
            if(label.Length>0)label=char.ToUpperInvariant(label[0])+label.Substring(1);
            if(!labels.Contains(label))labels.Add(label);
        }
        if(labels.Count<=maxSources)return string.Join(" · ",labels);
        int hidden=labels.Count-maxSources;labels.RemoveRange(maxSources,hidden);
        return string.Join(" · ",labels)+" +"+hidden;
    }
    // Presentation only: dissolved browning is visibly amber/brown in
    // proportion to its real extensive fond load per carrier gram. No mass,
    // taste, temperature or authority state is changed by this read.
    public float FondTint(float carrierGrams)
    {
        if(IsEmpty||carrierGrams<=.001f)return 0;
        double load=0;
        foreach(var row in entries)
            if(row.Key.StartsWith("fond:",StringComparison.OrdinalIgnoreCase))
                load+=Units(row.Value.Load);
        return (float)Math.Min(.78,Math.Max(0,load/Math.Max(.001,carrierGrams)*12));
    }
    public void Clear()=>entries?.Clear();
}
