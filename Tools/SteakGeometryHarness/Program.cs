using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;
using UnityEngine;

static class Program
{
    static int checks;
    static void Check(bool truth,string label){if(!truth)throw new Exception("FAIL: "+label);checks++;Console.WriteLine("PASS: "+label);}
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static bool Near(float a,float b,float e=.000001f)=>Math.Abs(a-b)<=e;
    static bool Near(Vector3 a,Vector3 b,float e=.000001f)=>(a-b).sqrMagnitude<=e*e;
    static bool AllSame(Vector3[] a,Vector3[] b)=>a.Length==b.Length&&a.Zip(b,(x,y)=>Near(x,y)).All(x=>x);
    static float[] Face(int index,float value){var f=new float[6];f[index]=value;return f;}
    static readonly Vector3 min=V(0,0,0),size=V(1,1,1),dimensions=V(.25f,.08f,.15f);
    static readonly Vector3[] dirs={V(0,1,0),V(0,-1,0),V(-1,0,0),V(1,0,0),V(0,0,1),V(0,0,-1)};
    static readonly Vector3[] U={V(1,0,0),V(1,0,0),V(0,0,1),V(0,0,-1),V(1,0,0),V(-1,0,0)};
    static readonly Vector3[] W={V(0,0,-1),V(0,0,1),V(0,1,0),V(0,1,0),V(0,1,0),V(0,1,0)};

    // Separate face vertices, same topology/edge sampling convention as
    // FoodArtMesh. Rounded fixture tests the duplicated contour seams; a
    // cube/slab fixture tests hard cut planes and very small dimensions.
    static Mesh Fixture(int n,bool rounded)
    {
        var verts=new List<Vector3>();var normals=new List<Vector3>();var tangents=new List<Vector4>();var tris=new List<int>();var uv=new List<float>();
        for(int face=0;face<6;face++)
        {
            int start=verts.Count;
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float gx=-.5f*MathF.Cos(MathF.PI*x/(n-1)),gy=-.5f*MathF.Cos(MathF.PI*y/(n-1));
                Vector3 p=dirs[face]*.5f+U[face]*gx+W[face]*gy;
                if(rounded)
                {
                    // Smooth cubic volume, matching seam positions by construction.
                    float r=MathF.Pow(MathF.Pow(2*p.x,8)+MathF.Pow(2*p.y,8)+MathF.Pow(2*p.z,8),1f/8f);
                    p=p*(.98f/r);
                }
                verts.Add(p);normals.Add(rounded?V(p.x*p.x*p.x,p.y*p.y*p.y,p.z*p.z*p.z).normalized:dirs[face]);
                tangents.Add(new Vector4(U[face].x,U[face].y,U[face].z,1));uv.Add(gx+.5f);uv.Add(gy+.5f);
            }
            for(int y=0;y<n-1;y++)for(int x=0;x<n-1;x++)
            {int a=start+y*n+x,b=a+1,c=a+n,e=c+1;tris.AddRange(new[]{a,b,c,b,e,c});}
        }
        return new Mesh(verts.ToArray(),normals.ToArray(),tangents.ToArray(),tris.ToArray(),uv.ToArray(),6);
    }
    static bool BoundsSafe(Vector3[] points)=>points.All(p=>Math.Abs(p.x)<=.500001f&&Math.Abs(p.y)<=.500001f&&Math.Abs(p.z)<=.500001f);
    static bool FacesValid(Vector3[] before,Vector3[] after,int[] tris)
    {
        for(int i=0;i<tris.Length;i+=3){int a=tris[i],b=tris[i+1],c=tris[i+2];var n0=Vector3.Cross(before[b]-before[a],before[c]-before[a]);var n=Vector3.Cross(after[b]-after[a],after[c]-after[a]);if(n0.sqrMagnitude>=1e-18f&&(Vector3.Dot(n,n0)<=0||n.sqrMagnitude<n0.sqrMagnitude*.0001f))return false;}return true;
    }
    static void ExportObj(string file,Vector3[] points,Vector3[] ns,int[] triangles,Vector3 metres)
    {
        using var writer=new StreamWriter(file);
        writer.WriteLine("# Cooker actual mesh-buffer fixture; meters, Z up; not a Unity capture");
        string F(float v)=>v.ToString("R",CultureInfo.InvariantCulture);
        foreach(var p in points)writer.WriteLine($"v {F(p.x*metres.x)} {F(-p.z*metres.z)} {F(p.y*metres.y)}");
        foreach(var n in ns)
        {
            var normal=V(n.x/metres.x,-n.z/metres.z,n.y/metres.y).normalized;
            writer.WriteLine($"vn {F(normal.x)} {F(normal.y)} {F(normal.z)}");
        }
        for(int i=0;i<triangles.Length;i+=3){int a=triangles[i]+1,b=triangles[i+1]+1,c=triangles[i+2]+1;writer.WriteLine($"f {a}//{a} {b}//{b} {c}//{c}");}
    }
    static void GenericProfiles()
    {
        // Actual production profile metrics/mesh builder with two entirely
        // different data-authored shapes and original-coordinate pigments.
        var tomato=new IngredientAppearanceProfile{gridResolution=29,shape=new[]{new IngredientAppearanceProfile.ShapeLobe{
            center=V(.5f,.5f,.5f),radius=V(.485f,.5f,.485f),power=2.1f,lobes=6,lobing=.032f,exteriorTint=new Color(.78f,.075f,.037f)}},
            pigments=new[]{new IngredientAppearanceProfile.PigmentVolume{center=V(.5f,.5f,.5f),radius=V(.14f,.35f,.2f),exterior=false,interior=true,tint=new Color(1.2f,3.5f,2.4f)}}};
        var mushroom=new IngredientAppearanceProfile{gridResolution=29,anchor=V(.5f,.48f,.5f),shape=new[]{
            new IngredientAppearanceProfile.ShapeLobe{center=V(.5f,.70f,.5f),radius=V(.49f,.30f,.49f),power=2.25f,exteriorTint=new Color(.61f,.45f,.28f)},
            new IngredientAppearanceProfile.ShapeLobe{center=V(.5f,.33f,.5f),radius=V(.17f,.33f,.17f),power=2.35f,exteriorTint=new Color(.91f,.85f,.74f)}}};
        var state=new FoodState();state.transform.localScale=V(.074f,.064f,.074f);
        Mesh whole=FoodArtMesh.Build(state,.065f,FoodAppearance.Potato,tomato);
        Check(whole.subMeshCount==6&&whole.vertices.Length==6*29*29&&whole.colors.Length==whole.vertices.Length,"generic authored profile uses actual six-face mesh and vertex pigment buffer");
        Check(BoundsSafe(whole.vertices)&&whole.normals.All(n=>Near(n.magnitude,1f,.002f)),"whole profiled tomato stays within physical proxy with valid normals");
        Check(whole.vertices.Min(v=>v.y)<-.49f&&whole.vertices.Max(v=>v.y)>.49f,"tomato reaches real support and proxy top");
        Check(tomato.Tint(V(.5f,.5f,.5f),false).g>2f&&tomato.Tint(V(.5f,.5f,.5f),true).g<.1f,"same original volume separates interior and peel pigments");
        var cut=new FoodState{FatMaskMin=V(.5f,0,0),FatMaskSize=V(.5f,1,1)};cut.transform.localScale=V(.037f,.064f,.074f);cut.isCut[2]=true;
        Mesh half=FoodArtMesh.Build(cut,.065f,FoodAppearance.Potato,tomato);
        Check(BoundsSafe(half.vertices)&&half.colors.Any(v=>v.g>1.5f)&&half.uv1.Where((_,i)=>i%2==0).Any(v=>v==0f),"fresh tomato slice exposes authored original-volume interior while retaining real peel");
        Check(half.vertices.Length==whole.vertices.Length&&half.triangles.Length>0,"cut uses same authored resolution and bounded valid topology");
        state.transform.localScale=V(.064f,.054f,.062f);Mesh button=FoodArtMesh.Build(state,.065f,FoodAppearance.Potato,mushroom);
        float stem=button.vertices.Where(p=>p.y<-.18f).Max(p=>MathF.Abs(p.x));
        float cap=button.vertices.Where(p=>p.y>.10f).Max(p=>MathF.Abs(p.x));
        Check(cap>stem*1.8f&&button.vertices.Min(p=>p.y)<-.49f,"mushroom cap/stem is a distinct shaped solid, not a rescaled tomato");
        Check(button.colors.Any(p=>p.r>.85f)&&button.colors.Any(p=>p.r<.65f)&&BoundsSafe(button.vertices),"authored cap and stem skin tint distinguish the same ingredient");
        var capSlice=new FoodState{FatMaskMin=V(.2f,.60f,0),FatMaskSize=V(.6f,.40f,1)};capSlice.transform.localScale=V(.0384f,.0216f,.062f);capSlice.isCut[1]=true;
        Mesh capCut=FoodArtMesh.Build(capSlice,.065f,FoodAppearance.Potato,mushroom);
        Check(BoundsSafe(capCut.vertices)&&capCut.triangles.Length>0&&capCut.uv1.Where((_,i)=>i%2==0).Any(v=>v==0f),"asymmetric cap slice finds real original volume and fresh cut interior");
        Check(FoodArtMesh.Build(state,.065f,FoodAppearance.Potato).colors.Length==0,"legacy profile-less mesh path does not acquire generic pigments");
    }
    static void Main(string[] args)
    {
        GenericProfiles();
        Check(SteakReliefMath.GridSize(dimensions)==33,"full steak receives denser 33x33 mesh grid");
        Check(SteakReliefMath.GridSize(V(.01f,.03f,.06f))==17,"small slices retain 17x17 floor");
        Check(SteakReliefMath.GridSize(V(.17f,.08f,.13f))==23,"medium steak resolution is bounded and odd");
        Check(SteakReliefMath.GridSize(V(5,5,5))==33,"grid cap prevents unbounded tessellation");
        var top=SteakReliefMath.Sample(V(.04f,.46f,.10f),min,size);
        var down=SteakReliefMath.Sample(V(.04f,-.46f,.10f),min,size);
        Check(Near(SteakReliefMath.Browning(top,Face(0,.8f)),.8f)&&Near(SteakReliefMath.Browning(down,Face(0,.8f)),0),"top heat cannot make opposite face rough");
        for(int i=0;i<6;i++)Check(Near(SteakReliefMath.Browning(SteakReliefMath.Sample(dirs[i]*.48f,min,size),Face(i,.9f)),.9f),"FoodState face ordering "+i);
        var edge=SteakReliefMath.Sample(V(.47f,.47f,0),min,size);
        Check(Near(SteakReliefMath.Browning(edge,Face(0,1)),.5f),"smooth equal influence on shared corner edge");
        Check(Near(top.Pattern,SteakReliefMath.Sample(top.Local,min,size).Pattern),"original coordinate mask deterministic");
        var q=V(.65f,.7f,.5f);
        var original=SteakReliefMath.Sample(q-V(.5f,.5f,.5f),min,size);
        var slice=SteakReliefMath.Sample(V(.1f,.2f,0),V(.5f,0,0),V(.25f,1,1));
        Check(Near(original.Pattern,slice.Pattern,2e-5f),"same original volume coordinate retains mask after cut");
        Check(Near(SteakReliefMath.Displace(top,new float[6],dimensions),top.Local),"raw geometry exactly unchanged");
        Check(Near(SteakReliefMath.Displace(top,Face(0,.04f),dimensions),top.Local),"no raised bumps below sear onset");
        Check(Near(SteakReliefMath.Displace(down,Face(0,1),dimensions),down.Local),"unheated lower face remains base geometry");
        float first=SteakReliefMath.DisplacementMetres(top.Local,SteakReliefMath.Displace(top,Face(0,.18f),dimensions),dimensions);
        float later=SteakReliefMath.DisplacementMetres(top.Local,SteakReliefMath.Displace(top,Face(0,.8f),dimensions),dimensions);
        Check(later>=first&&later<=SteakReliefMath.MaximumMetres+.000001f,"actual displacement increases with browning in metres");
        Check(Near(SteakReliefMath.Growth(0),0)&&Near(SteakReliefMath.Growth(.8f),1),"continuous bounded growth policy");
        Check(SteakReliefMath.Amplitude(V(.15f,.03f,.004f))<=.000301f,"very thin pieces respect thickness-scaled amplitude");
        var positions=new List<Vector3>();var changes=new List<float>();
        for(int y=0;y<40;y++)for(int x=0;x<40;x++)
        {
            var p=V(-.37f+x*.74f/39,.46f,-.37f+y*.74f/39);var s=SteakReliefMath.Sample(p,min,size);
            var output=SteakReliefMath.Displace(s,Face(0,.9f),dimensions);positions.Add(output);changes.Add((output.y-p.y)*dimensions.y);
            if(SteakReliefMath.DisplacementMetres(p,output,dimensions)>SteakReliefMath.MaximumMetres+.00001f)throw new Exception("out of bounds displacement");
        }
        Check(BoundsSafe(positions.ToArray()),"all randomized bumps stay within original proxy");
        Check(changes.Max()>.0004f&&changes.Min()<-.0004f,"actual surface includes visible raised peaks and recessed pits");
        var freshCut=SteakReliefMath.Sample(V(.5f,0,0),V(.35f,0,0),V(.25f,1,1));
        Check(Near(SteakReliefMath.Displace(freshCut,Face(0,1),dimensions),freshCut.Local),"fresh vertical cut interior stays smooth when only top was seared");

        var mesh=Fixture(33,true);var basis=mesh.vertices;var baseNormals=mesh.normals;var baseTangents=mesh.tangents;var tris=(int[])mesh.triangles.Clone();var uv=(float[])mesh.uv.Clone();
        var relief=new SteakCrustRelief(mesh,min,size);
        Check(relief.VertexCount==6*33*33&&mesh.IsDynamic,"actual mesh buffer cached with six dense faces");
        relief.Refresh(new float[6],dimensions,true);
        Check(mesh.VertexWrites==0&&AllSame(basis,mesh.vertices),"raw initial mesh does not upload/rebuild vertices");
        var crust=Face(0,.8f);var beforeFace=(float[])crust.Clone();
        relief.Refresh(crust,dimensions,true);
        var changed=mesh.vertices;var newNormals=mesh.normals;
        Check(mesh.VertexWrites==1&&mesh.NormalWrites==1&&mesh.TangentWrites==1&&mesh.BoundsUpdates==1,"real displaced vertex, normal, tangent and bounds buffers uploaded");
        Check(!AllSame(basis,changed)&&relief.MaxDisplacementMetres>.0004f&&relief.AppliedFactor>0,"nonzero actual geometry motion beyond texture maps");
        Check(relief.MaxDisplacementMetres<=SteakReliefMath.MaximumMetres+.00001f&&BoundsSafe(changed),"mesh has physical metre cap and stays in proxy");
        Check(!AllSame(baseNormals,newNormals)&&newNormals.All(n=>Near(n.magnitude,1f,.001f)),"real geometric lighting normals updated and unit length");
        Check(newNormals.Zip(mesh.tangents,(n,t)=>Math.Abs(Vector3.Dot(n,V(t.x,t.y,t.z)))<.001f).All(x=>x),"tangent basis remains perpendicular to normal");
        Check(FacesValid(basis,changed,tris),"actual displaced triangles remain oriented and noncollapsed");
        Check(tris.SequenceEqual(mesh.triangles)&&uv.SequenceEqual(mesh.uv)&&mesh.subMeshCount==6,"indices, UVs and six material submeshes unchanged");
        Check(beforeFace.SequenceEqual(crust),"input browning values not modified");
        var duplicate=new Dictionary<(int,int,int),int>();int seams=0;
        for(int i=0;i<basis.Length;i++)
        {
            var p=basis[i];var key=((int)MathF.Round(p.x*10000),(int)MathF.Round(p.y*10000),(int)MathF.Round(p.z*10000));
            if(duplicate.TryGetValue(key,out int j)&&(basis[i]-basis[j]).sqrMagnitude<4e-10f)
            {if(!Near(changed[i],changed[j],.000001f))throw new Exception("cracked duplicate position");seams++;}
            else duplicate[key]=i;
        }
        Check(seams>100,"duplicate edge vertices weld to identical displaced positions");
        relief.Refresh(crust,dimensions,true);Check(mesh.VertexWrites==1,"unchanged face does not upload geometry each frame");
        relief.Refresh(Face(0,.81f),dimensions,true);Check(mesh.VertexWrites==1,"sub-threshold change does not upload");
        relief.Refresh(Face(0,.85f),dimensions,true);Check(mesh.VertexWrites==2,"meaningful browning updates mesh");
        relief.Refresh(Face(0,.85f),V(.245f,.08f,.15f),true);Check(mesh.VertexWrites==3,"size change recomputes metre scale");
        relief.Refresh(crust,dimensions,false);
        Check(AllSame(basis,mesh.vertices)&&AllSame(baseNormals,mesh.normals)&&relief.MaxDisplacementMetres==0,"A/B off restores original geometry and normals");
        Check(baseTangents.Zip(mesh.tangents,(a,b)=>a.x==b.x&&a.y==b.y&&a.z==b.z&&a.w==b.w).All(x=>x),"A/B off restores tangent frames exactly");
        relief.Refresh(crust,dimensions,true);Check(AllSame(changed,mesh.vertices),"reenabling yields exact deterministic shape, no cumulative drift");
        relief.Refresh(new float[6],dimensions,true);Check(AllSame(basis,mesh.vertices),"unseared reset returns base mesh");
        var thin=Fixture(17,false);var flat=thin.vertices;var thinDim=V(.18f,.008f,.12f);var thinRelief=new SteakCrustRelief(thin,V(.2f,.15f,0),V(.6f,.1f,1));
        thinRelief.Refresh(new[]{1f,1f,1f,1f,1f,1f},thinDim,true);
        Check(thinRelief.MaxDisplacementMetres>0&&thinRelief.MaxDisplacementMetres<=SteakReliefMath.Amplitude(thinDim)+.00001f,"thin cooked slice still gets bounded real relief");
        Check(BoundsSafe(thin.vertices)&&FacesValid(flat,thin.vertices,thin.triangles),"thin slice does not invert triangles or exceed proxy");
        // Run the actual production FoodArtMesh builder, not just the
        // synthetic cube: intact steak, fresh cut and a small sliver.
        var actualState=new FoodState();actualState.transform.localScale=dimensions;
        var actual=FoodArtMesh.Build(actualState,.065f,FoodAppearance.Steak);
        var originalVertices=actual.vertices;var originalNormals=actual.normals;var actualTriangles=actual.triangles;var actualUv=(float[])actual.uv.Clone();var actualUv1=(float[])actual.uv1.Clone();
        Check(actual.vertices.Length==6*33*33&&actual.subMeshCount==6,"actual FoodArtMesh whole steak generates dense six-face mesh");
        var actualRelief=new SteakCrustRelief(actual,min,size);actualRelief.Refresh(Face(0,.8f),dimensions,true);
        Check(actualRelief.MaxDisplacementMetres>.001f&&Near(actualRelief.AppliedFactor,1f),"actual curved steak retains visible geometry relief after face safety checks");
        Check(FacesValid(originalVertices,actual.vertices,actualTriangles)&&BoundsSafe(actual.vertices),"actual steak mesh has valid wound triangles and proxy bounds");
        Check(actualUv.SequenceEqual(actual.uv)&&actualUv1.SequenceEqual(actual.uv1)&&actualTriangles.SequenceEqual(actual.triangles),"actual builder UV channels, indices and coating face routing intact");
        Console.WriteLine($"Actual full steak factor {actualRelief.AppliedFactor:F2}, max relief {actualRelief.MaxDisplacementMetres*1000:F3} mm.");
        if(args.Length==2&&args[0]=="--export")
        {
            Directory.CreateDirectory(args[1]);
            ExportObj(Path.Combine(args[1],"base.obj"),originalVertices,originalNormals,actualTriangles,dimensions);
            ExportObj(Path.Combine(args[1],"relief.obj"),actual.vertices,actual.normals,actualTriangles,dimensions);
        }
        actualRelief.Refresh(new[]{1.3f,.9f,.6f,.7f,.5f,.5f},dimensions,true);
        Check(actualRelief.MaxDisplacementMetres>.0006f&&FacesValid(originalVertices,actual.vertices,actualTriangles),"actual all-face advanced crust remains valid and textured");
        var sliceState=new FoodState();sliceState.transform.localScale=V(.055f,.08f,.15f);sliceState.FatMaskMin=V(.35f,0,0);sliceState.FatMaskSize=V(.22f,1,1);sliceState.isCut[2]=sliceState.isCut[3]=true;
        var actualSlice=FoodArtMesh.Build(sliceState,.065f,FoodAppearance.Steak);var sliceBase=actualSlice.vertices;
        var sliceRelief=new SteakCrustRelief(actualSlice,sliceState.FatMaskMin,sliceState.FatMaskSize);sliceRelief.Refresh(Face(0,.8f),sliceState.transform.localScale,true);
        Check(sliceRelief.MaxDisplacementMetres>.0008f&&Near(sliceRelief.AppliedFactor,1f)&&BoundsSafe(actualSlice.vertices)&&FacesValid(sliceBase,actualSlice.vertices,actualSlice.triangles),"actual clipped steak slice retains inherited crust without invalid triangles");
        // Both actual flat cut centers are not on the top sear: unchanged.
        var cutVertices=sliceBase.Select((p,i)=>(p,i)).Where(v=>Math.Abs(v.p.x)>.49f&&Math.Abs(v.p.y)<.2f&&Math.Abs(v.p.z)<.2f).ToArray();
        Check(cutVertices.Length>0&&cutVertices.All(v=>Near(v.p,actualSlice.vertices[v.i],.00002f)),"actual fresh cut centers stay unchanged when only top cooked");
        Console.WriteLine($"Actual cut steak factor {sliceRelief.AppliedFactor:F2}, max relief {sliceRelief.MaxDisplacementMetres*1000:F3} mm.");
        var sliver=new FoodState();sliver.transform.localScale=V(.008f,.009f,.009f);sliver.FatMaskMin=V(.9f,.9f,.9f);sliver.FatMaskSize=V(.03f,.05f,.06f);sliver.isCut[0]=sliver.isCut[2]=true;
        var sliverMesh=FoodArtMesh.Build(sliver,.065f,FoodAppearance.Steak);var sliverBase=sliverMesh.vertices;
        var sliverRelief=new SteakCrustRelief(sliverMesh,sliver.FatMaskMin,sliver.FatMaskSize);sliverRelief.Refresh(new[]{1f,1f,1f,1f,1f,1f},sliver.transform.localScale,true);
        Check(BoundsSafe(sliverMesh.vertices)&&FacesValid(sliverBase,sliverMesh.vertices,sliverMesh.triangles),"actual small corner fallback remains visible and valid");
        var potatoState=new FoodState();potatoState.transform.localScale=dimensions;
        var potato=FoodArtMesh.Build(potatoState,.065f,FoodAppearance.Potato);
        Check(potato.vertices.Length==6*17*17,"nonsteak actual builder keeps original 17x17 density");
        Console.WriteLine($"Steak geometry: {checks}/{checks} checks passed; welded duplicate edges {seams}; good-sear relief {later*1000:F3} mm at sample, full patch {changes.Min()*1000:F3} to +{changes.Max()*1000:F3} mm.");
    }
}
