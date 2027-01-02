using UnityEngine;
using UnityEngine.Rendering;

// Visual shallow free surface fitted to the same concave bowl mesh. The
// closed contact line follows the inner wall at its local wave height.
// A reusable fixed polar mesh, damped impact rings and inertial tilt are
// sufficient at kitchen-camera scale. No particles or vertices own grams.
public sealed class BowlLiquidSurface
{
    const int Rings=9, Segments=48, Impacts=4;
    readonly Transform parent;
    readonly GameObject surface;
    readonly Mesh mesh;
    readonly Material material;
    readonly Vector3[] vertices=new Vector3[1+Rings*Segments];
    readonly Vector2[] directions=new Vector2[Segments];
    readonly Vector2[] hits=new Vector2[Impacts];
    readonly float[] ages=new float[Impacts], strengths=new float[Impacts];
    Vector3 previousPosition, previousVelocity;
    Vector2 tilt;
    int nextHit;
    bool initialized,wasMoving;
    float level=BowlSurfacePolicy.Bottom, mobility=1f, nextMeshTime, phase, agitation, lastFraction=-1;
    public float LocalLevel=>level;
    public bool Visible=>surface.activeSelf;
    public BowlLiquidSurface(Transform parent,string name)
    {
        this.parent=parent;
        surface=new GameObject(name);surface.transform.SetParent(parent,false);
        mesh=new Mesh{name=name+" conforming free surface"};mesh.MarkDynamic();
        surface.AddComponent<MeshFilter>().sharedMesh=mesh;
        var render=surface.AddComponent<MeshRenderer>();
        material=EggVisual.CreateMaterial(name,new Color(.87f,.82f,.62f),.82f);
        render.sharedMaterial=material;render.shadowCastingMode=ShadowCastingMode.Off;
        render.receiveShadows=true;
        var triangles=new int[Segments*3+(Rings-1)*Segments*6];int t=0;
        for(int j=0;j<Segments;j++)
        {
            float a=j*Mathf.PI*2/Segments;directions[j]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            triangles[t++]=0;triangles[t++]=1+(j+1)%Segments;triangles[t++]=1+j;
        }
        for(int ring=1;ring<Rings;ring++)for(int j=0;j<Segments;j++)
        {
            int a=1+(ring-1)*Segments+j,b=1+(ring-1)*Segments+(j+1)%Segments,c=a+Segments,d=b+Segments;
            triangles[t++]=a;triangles[t++]=b;triangles[t++]=c;
            triangles[t++]=b;triangles[t++]=d;triangles[t++]=c;
        }
        mesh.vertices=vertices;mesh.triangles=triangles;
        for(int i=0;i<Impacts;i++)ages[i]=10f;
        surface.SetActive(false);
    }
    public void SyncLevel(MixBatch batch){level=BowlSurfacePolicy.Level(BowlSurfacePolicy.FillFraction(batch));}
    public void Impact(Vector3 world,float grams)
    {
        if(grams<=0)return;
        Vector3 p=parent.InverseTransformPoint(world);
        // Continuous pour packets at a stable location sustain a single
        // ring for a short interval instead of spawning one mesh per frame.
        int last=(nextHit+Impacts-1)%Impacts;
        var at=new Vector2(p.x,p.z);
        if(ages[last]<.11f&&(hits[last]-at).sqrMagnitude<.015f)
        {
            strengths[last]=Mathf.Min(.07f,strengths[last]+grams*.006f);return;
        }
        int i=nextHit;nextHit=(nextHit+1)%Impacts;
        hits[i]=at;ages[i]=0;strengths[i]=Mathf.Min(.07f,.008f+grams*.008f);
        nextMeshTime=0;
    }
    static Color FluidColor(MixIngredient i)=>i switch {
        MixIngredient.Acid=>new Color(.83f,.77f,.41f),MixIngredient.Water=>new Color(.76f,.86f,.89f),
        MixIngredient.Oil=>new Color(.84f,.69f,.25f),MixIngredient.Milk=>new Color(.95f,.945f,.90f),
        MixIngredient.White=>new Color(.82f,.88f,.76f),_=>MixingSupply.IngredientColor(i)};
    public static void Appearance(MixBatch batch,out Color color,out float alpha,out float smooth,out float mobility)
    {
        color=Color.black;alpha=0;smooth=0;mobility=0;
        float mass=batch.Mass;
        for(int i=0;i<MixBatch.IngredientCount;i++)
        {
            var ingredient=(MixIngredient)i;float f=batch[ingredient]/Mathf.Max(.001f,mass);
            color+=FluidColor(ingredient)*f;
            var appearance=IngredientAppearance(ingredient);
            alpha+=appearance.x*f;smooth+=appearance.y*f;mobility+=appearance.z*f;
        }
        var result=batch.Result==MixResult.Unmixed?batch.Candidate:batch.Result;
        float work=batch.Progress;
        if(result==MixResult.Split||result==MixResult.Curdled)work=1f;
        if(result!=MixResult.Unmixed&&result!=MixResult.Empty)
        {
            color=Color.Lerp(color,MixingSupply.ResultColor(result),work);
            alpha=Mathf.Lerp(alpha,1f,work);smooth=Mathf.Lerp(smooth,result==MixResult.Dough||result==MixResult.Meringue?.36f:.72f,work);
            mobility=Mathf.Lerp(mobility,result==MixResult.BeatenEgg?.65f:result==MixResult.Dough?.025f:.18f,work);
        }
        if(batch.CookProgress>.001f){color=Color.Lerp(color,VesselTransfer.ColorOf(batch),Mathf.Clamp01(batch.CookProgress+batch.CookBrowning));mobility*=1f-.9f*batch.CookProgress;}
        if(batch.HasSolubleSolids)
        {color=VesselTransfer.ColorOf(batch);alpha=Mathf.Max(alpha,.38f+.58f*batch.SauceViscosity);
         smooth=Mathf.Lerp(.66f,.43f,batch.SauceViscosity);mobility*=1f-.9f*batch.SauceViscosity;
         smooth=Mathf.Lerp(smooth,.20f,Mathf.Clamp01((batch.CookBrowning-1f)/.38f));}
        else if(batch.ExtraFlavor.FondTint(mass)>0)
        {color=VesselTransfer.ColorOf(batch);alpha=Mathf.Max(alpha,.28f+.24f*batch.ExtraFlavor.FondTint(mass));smooth=Mathf.Min(smooth,.72f);}
        color.a=1;
    }
    public static Vector3 IngredientAppearance(MixIngredient i)=>i switch {
        MixIngredient.Water=>new Vector3(.28f,.96f,1f),MixIngredient.Acid=>new Vector3(.55f,.88f,.94f),
        MixIngredient.Oil=>new Vector3(.58f,.96f,.75f),MixIngredient.RenderedFat=>new Vector3(.66f,.92f,.63f),
        MixIngredient.White=>new Vector3(.53f,.84f,.67f),MixIngredient.Milk=>new Vector3(.97f,.72f,.91f),
        MixIngredient.Yolk=>new Vector3(.98f,.80f,.37f),MixIngredient.Butter=>new Vector3(.98f,.62f,.35f),
        MixIngredient.SolubleSolids=>new Vector3(.86f,.55f,.06f),
        _=>new Vector3(1f,.30f,.08f)};
    public static Color StreamColor(MixIngredient i)=>FluidColor(i);
    public void Refresh(MixBatch batch,float agitation)
    {
        float dt=Mathf.Clamp(Time.deltaTime,.0001f,.10f);
        Vector3 position=parent.position;
        if(!initialized){previousPosition=position;initialized=true;}
        Vector3 velocity=(position-previousPosition)/dt;
        Vector3 acceleration=Vector3.ClampMagnitude((velocity-previousVelocity)/dt,18f);
        previousPosition=position;previousVelocity=velocity;
        if(batch.Mass<=.001f){surface.SetActive(false);level=BowlSurfacePolicy.Bottom;lastFraction=-1;tilt=Vector2.zero;for(int i=0;i<Impacts;i++)ages[i]=10;return;}
        surface.SetActive(true);
        float fraction=BowlSurfacePolicy.FillFraction(batch);
        level=BowlSurfacePolicy.Level(fraction);
        Appearance(batch,out Color color,out float alpha,out float smooth,out mobility);
        EggVisual.Paint(material,color,smooth,alpha);
        Vector3 local=parent.InverseTransformDirection(-acceleration+Vector3.down*9.81f);
        Vector2 desired=Vector2.ClampMagnitude(new Vector2(local.x,local.z)*.025f*mobility,.14f);
        tilt=Vector2.Lerp(tilt,desired,1f-Mathf.Exp(-dt*5.5f));
        this.agitation=agitation;phase=Mathf.Repeat(phase+dt*5f,Mathf.PI*2);
        bool moving=tilt.sqrMagnitude>.000001f||agitation>.01f;
        for(int i=0;i<Impacts;i++){ages[i]+=dt;moving|=ages[i]<2.5f;}
        bool changed=Mathf.Abs(lastFraction-fraction)>.000001f;
        if(!changed&&!moving&&!wasMoving)return;
        if(!changed&&moving&&Time.time<nextMeshTime)return;
        nextMeshTime=Time.time+.033f;
        lastFraction=fraction;wasMoving=moving;Rebuild();
    }
    float Height(Vector2 p)
    {
        float wave=Vector2.Dot(tilt,p);
        for(int i=0;i<Impacts;i++)wave+=BowlSurfacePolicy.Wave(Vector2.Distance(hits[i],p),ages[i],strengths[i],mobility);
        if(agitation>.01f)wave+=Mathf.Min(.023f,agitation*.013f)*mobility*Mathf.Sin(phase+p.x*13f+p.y*8f);
        return BowlSurfacePolicy.LimitHeight(level,wave);
    }
    void Rebuild()
    {
        vertices[0]=new Vector3(0,Height(Vector2.zero),0);
        for(int ring=1;ring<=Rings;ring++)for(int j=0;j<Segments;j++)
        {
            Vector2 dir=directions[j];float f=ring/(float)Rings;
            float h=Height(dir*(BowlSurfacePolicy.Radius(level)*f));
            float radius=(BowlSurfacePolicy.Radius(h)-.0015f)*f;
            vertices[1+(ring-1)*Segments+j]=new Vector3(dir.x*radius,h,dir.y*radius);
        }
        mesh.SetVertices(vertices);mesh.RecalculateNormals();mesh.RecalculateBounds();
    }
    public float SurfaceY(Vector3 world)
    {
        Vector3 p=parent.InverseTransformPoint(world);float radius=new Vector2(p.x,p.z).magnitude;
        float y=Height(new Vector2(p.x,p.z));
        // An off-center stream first contacts the sloping real bowl wall.
        if(radius>BowlSurfacePolicy.Radius(y))
        {
            float lo=y,hi=.50f;for(int i=0;i<10;i++){float mid=(lo+hi)*.5f;if(BowlSurfacePolicy.Radius(mid)<radius)lo=mid;else hi=mid;}
            y=(lo+hi)*.5f;
        }
        return parent.TransformPoint(new Vector3(p.x,y,p.z)).y;
    }
    public void Dispose(){if(surface)Object.Destroy(surface);if(mesh)Object.Destroy(mesh);if(material)Object.Destroy(material);}
}
