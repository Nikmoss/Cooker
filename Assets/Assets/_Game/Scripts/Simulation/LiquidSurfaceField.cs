using System;

// Conservative, vessel-local shallow-water approximation. Each active cell
// stores local depth; adding a volume increases the arithmetic mean by the
// authored depth increment. Symmetric pair fluxes level each separate phase.
// Pan remains the authority for grams, heat and capacity (not a Navier-Stokes solver).
public sealed class LiquidSurfaceField
{
    const int N=25;
    const float Radius=.48f;
    const float Step=1f/60f;
    const float Spacing=2f*Radius/(N-1);
    readonly float[] cells=new float[N*N], delta=new float[N*N];
    readonly bool[] wettable=new bool[N*N];
    int count;
    float debt,expectedDepth,timeSinceDeposit;
    bool spreading;

    public LiquidSurfaceField()
    {
        for(int z=0;z<N;z++)for(int x=0;x<N;x++)
        {
            float px=Coord(x),pz=Coord(z);
            wettable[z*N+x]=px*px+pz*pz<=Radius*Radius+.000001f;
            if(wettable[z*N+x])count++;
        }
    }

    static float Coord(int i)=>i*Spacing-Radius;
    static float Clamp(float v,float a,float b)=>Math.Max(a,Math.Min(b,v));
    public int CellCount=>count;
    public bool IsSpreading=>spreading;
    public float MeanDepth
    {
        get { double sum=0;for(int i=0;i<cells.Length;i++)sum+=cells[i];return (float)(sum/count); }
    }

    public void SetUniform(float depth)
    {
        for(int i=0;i<cells.Length;i++)cells[i]=wettable[i]?Math.Max(0,depth):0;
        debt=0;expectedDepth=Math.Max(0,depth);timeSinceDeposit=0;spreading=false;
    }

    public void MatchMean(float depth)
    {
        depth=Math.Max(0,depth);
        float mean=expectedDepth;
        if(depth<=1e-8f){SetUniform(0);return;}
        if(mean<=1e-8f){SetUniform(depth);return;}
        float ratio=depth/mean;
        if(Math.Abs(ratio-1f)<.00001f)return;
        for(int i=0;i<cells.Length;i++)cells[i]*=ratio;
        expectedDepth=depth;
    }

    public void Deposit(float depth,float localX,float localZ)
    {
        if(depth<=0f)return;
        expectedDepth+=depth;spreading=true;timeSinceDeposit=0f;
        float r=(float)Math.Sqrt(localX*localX+localZ*localZ);
        if(r>Radius-.018f){float f=(Radius-.018f)/Math.Max(.00001f,r);localX*=f;localZ*=f;}
        // Spread the incoming volume across a small contact footprint rather
        // than one infinitely deep spike. The footprint remains localized.
        float reach=Math.Min(.44f,.075f+(float)Math.Sqrt(depth/.01f)*.10f);
        float weight=0f;
        int nearest=-1;float best=float.MaxValue;
        for(int z=0;z<N;z++)for(int x=0;x<N;x++)
        {
            int k=z*N+x;if(!wettable[k])continue;
            float dx=Coord(x)-localX,dz=Coord(z)-localZ,d=dx*dx+dz*dz;
            if(d<best){best=d;nearest=k;}
            if(d<reach*reach)weight+=1f-d/(reach*reach);
        }
        if(weight<=0f){if(nearest>=0)cells[nearest]+=depth*count;return;}
        float volume=depth*count;
        for(int z=0;z<N;z++)for(int x=0;x<N;x++)
        {
            int k=z*N+x;if(!wettable[k])continue;
            float dx=Coord(x)-localX,dz=Coord(z)-localZ,d=dx*dx+dz*dz;
            if(d<reach*reach)cells[k]+=volume*(1f-d/(reach*reach))/weight;
        }
    }

    // Mean-equivalent volume within a local scoop footprint. Unlike a
    // global mass query, a spoon cannot withdraw from a distant puddle.
    public float AvailableDepth(float localX,float localZ,float radius)
    {
        if(float.IsNaN(localX)||float.IsNaN(localZ)||float.IsNaN(radius)||radius<=0f)return 0;
        double sum=0;float r2=radius*radius;
        for(int z=0;z<N;z++)for(int x=0;x<N;x++)
        {
            int k=z*N+x;if(!wettable[k])continue;
            float dx=Coord(x)-localX,dz=Coord(z)-localZ;
            if(dx*dx+dz*dz<=r2)sum+=cells[k];
        }
        return count>0?(float)(sum/count):0;
    }

    // Withdraw only available volume from the scoop region. Return actual
    // mean depth removed so the pan can debit exactly the same grams.
    public float Withdraw(float depth,float localX,float localZ,float radius)
    {
        if(float.IsNaN(depth)||float.IsInfinity(depth)||depth<=0f)return 0;
        float available=AvailableDepth(localX,localZ,radius);
        if(available<=1e-8f)return 0;
        float removed=Math.Min(available,Math.Min(depth,expectedDepth));
        float keep=1f-removed/available,r2=radius*radius;
        for(int z=0;z<N;z++)for(int x=0;x<N;x++)
        {
            int k=z*N+x;if(!wettable[k])continue;
            float dx=Coord(x)-localX,dz=Coord(z)-localZ;
            if(dx*dx+dz*dz<=r2)cells[k]*=keep;
        }
        expectedDepth=Math.Max(0,expectedDepth-removed);
        if(expectedDepth<=1e-8f)SetUniform(0);
        else {spreading=true;timeSinceDeposit=0f;}
        return removed;
    }

    public void Advance(float dt,float rate)
    {
        if(dt<=0f || rate<=0f || !spreading)return;
        timeSinceDeposit+=dt;
        if(timeSinceDeposit>=12f){if(expectedDepth>=.00030f)SetUniform(expectedDepth);else spreading=false;return;}
        debt=Math.Min(.25f,debt+dt);
        float alpha=Math.Min(.235f,rate*Step);
        while(debt+1e-7f>=Step)
        {
            debt-=Step;
            Array.Clear(delta,0,delta.Length);
            for(int z=0;z<N;z++)for(int x=0;x<N;x++)
            {
                int k=z*N+x;if(!wettable[k])continue;
                if(x+1<N && wettable[k+1])Transfer(k,k+1,alpha);
                if(z+1<N && wettable[k+N])Transfer(k,k+N,alpha);
            }
            for(int i=0;i<cells.Length;i++)cells[i]=Math.Max(0,cells[i]+delta[i]);
        }
    }

    void Transfer(int a,int b,float alpha)
    {
        float da=cells[a],db=cells[b];
        // Surface tension resists spreading a tiny residue into new dry
        // cells. This keeps small melted deposits visible as little puddles.
        if(Math.Min(da,db)<.00008f && Math.Max(da,db)<.00032f)return;
        float flux=(da-db)*alpha;
        delta[a]-=flux;delta[b]+=flux;
    }

    public float Sample(float x,float z)
    {
        if(x*x+z*z>Radius*Radius+.00001f)return 0;
        float fx=Clamp((x+Radius)/Spacing,0,N-1),fz=Clamp((z+Radius)/Spacing,0,N-1);
        int ix=Math.Min(N-2,(int)fx),iz=Math.Min(N-2,(int)fz);
        float u=fx-ix,v=fz-iz,sum=0,w=0;
        void Include(int k,float weight)
        {
            if(!wettable[k])return;
            sum+=cells[k]*weight;w+=weight;
        }
        int a=iz*N+ix;
        Include(a,(1-u)*(1-v));Include(a+1,u*(1-v));Include(a+N,(1-u)*v);Include(a+N+1,u*v);
        return w>1e-6f?sum/w:0;
    }

    public float Coverage(float minimumDepth)
    {
        int n=0;for(int i=0;i<cells.Length;i++)if(wettable[i]&&cells[i]>=minimumDepth)n++;
        return (float)n/count;
    }
}
