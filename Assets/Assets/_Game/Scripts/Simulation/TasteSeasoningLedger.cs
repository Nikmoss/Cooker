using System;
using System.Collections.Generic;
using UnityEngine;

// Extensive retained dose mass, separate from the legacy face-strength score.
// A physical direct dose is recorded once; mirrored coating doses are not.
[Serializable]
public sealed class TasteSeasoningLedger
{
    [Serializable]
    sealed class Entry
    {
        public MixIngredient ingredient;
        public float[] grams = new float[6];
    }
    [SerializeField] List<Entry> entries = new();
    public float TotalMass
    {
        get { float total=0; foreach(var row in entries)foreach(float grams in row.grams)total+=grams; return total; }
    }

    public void Add(MixIngredient ingredient, float grams, int side)
    {
        if(side<0||side>=6||grams<=0||float.IsNaN(grams)||float.IsInfinity(grams))return;
        if(ingredient!=MixIngredient.Salt && ingredient!=MixIngredient.Pepper && ingredient!=MixIngredient.Chili)return;
        var row=entries.Find(e=>e.ingredient==ingredient);
        if(row==null){row=new Entry{ingredient=ingredient};entries.Add(row);}
        row.grams[side]+=grams;
    }

    public float Grams(MixIngredient ingredient,int side)
        =>side>=0&&side<6?(entries.Find(e=>e.ingredient==ingredient)?.grams[side]??0):0;

    public TastePortion TasteAt(int side,Func<MixIngredient,TasteLoad> coefficients=null)
    {
        if(side<0||side>=6)return default;
        double mass=0;TasteLoad load=default;coefficients??=TasteMix.PerGram;
        foreach(var row in entries)
        {
            float grams=row.grams[side];
            mass+=grams;load+=coefficients(row.ingredient).Scale(grams);
        }
        return new TastePortion(mass,load);
    }

    // Existing cut coordinates use a unit proxy [-.5,.5]. Parallel faces
    // partition their mass by area. An original end face belongs to only one
    // child; the newly exposed cut plane is never seasoned by inheritance.
    public static float FaceShare(int side,int axis,float from,float to,int cutSide)
    {
        if(side<0||side>=6||axis<0||axis>2||side==cutSide||to<=from)return 0;
        int faceAxis=side<2?1:side<4?0:2;
        if(faceAxis!=axis)return Mathf.Clamp01(to-from);
        bool negative=side==1||side==2||side==5;
        return negative?(from<=-.499999f?1:0):(to>=.499999f?1:0);
    }

    public TasteSeasoningLedger Slice(int axis,float from,float to,int cutSide)
    {
        var next=new TasteSeasoningLedger();
        foreach(var row in entries)for(int side=0;side<6;side++)
            next.Add(row.ingredient,row.grams[side]*FaceShare(side,axis,from,to,cutSide),side);
        return next;
    }

    public TasteSeasoningLedger Fraction(float fraction)
    {
        var next=new TasteSeasoningLedger();fraction=Mathf.Clamp01(fraction);
        foreach(var row in entries)for(int side=0;side<6;side++)
            next.Add(row.ingredient,row.grams[side]*fraction,side);
        return next;
    }

    public MixBatch AsBatch(float temperature)
    {
        var batch=new MixBatch(Mathf.Max(.001f,TotalMass+.001f));
        AppendTo(batch,temperature);
        return batch;
    }

    public void AppendTo(MixBatch target,float temperature)
    {
        if(target==null)return;
        foreach(var row in entries)foreach(float grams in row.grams)
            if(grams>0)target.Add(row.ingredient,grams,temperature);
    }
}
