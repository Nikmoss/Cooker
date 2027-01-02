using System.Collections.Generic;
using UnityEngine;

// Original procedural meshes, all expressed in the ingredient's unit proxy
// coordinates. Separate semantic surfaces let egg white, yolk and crust
// evolve independently without changing physics collision geometry.
public static class EggMeshFactory
{
    static Mesh Lathe(string name,Vector2[] profile,float irregular,int topStart,int sides=40)
    {
        var vertices=new List<Vector3>(profile.Length*(sides+1));
        var uv=new List<Vector2>(vertices.Capacity);
        var bottom=new List<int>();var top=new List<int>();
        for(int i=0;i<profile.Length;i++)
        for(int j=0;j<=sides;j++)
        {
            float angle=2f*Mathf.PI*j/sides;
            float wave=1f+irregular*(.51f*Mathf.Sin(3f*angle+.7f)+
                                      .34f*Mathf.Sin(5f*angle+1.3f)+.15f*Mathf.Sin(9f*angle));
            float radius=profile[i].x*wave;
            vertices.Add(new Vector3(radius*Mathf.Cos(angle),profile[i].y,radius*Mathf.Sin(angle)));
            uv.Add(new Vector2(j/(float)sides,i/(float)(profile.Length-1)));
        }
        for(int i=0;i<profile.Length-1;i++)
        {
            var triangles=i>=topStart?top:bottom;
            for(int j=0;j<sides;j++)
            {
                int a=i*(sides+1)+j,b=a+1,c=a+sides+1,d=c+1;
                triangles.Add(a);triangles.Add(c);triangles.Add(b);
                triangles.Add(b);triangles.Add(c);triangles.Add(d);
            }
        }
        var mesh=new Mesh{name=name};
        mesh.SetVertices(vertices);mesh.SetUVs(0,uv);
        mesh.subMeshCount=2;
        mesh.SetTriangles(bottom,0,false);mesh.SetTriangles(top,1,false);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh Whole()
    {
        var points=new Vector2[25];
        for(int i=0;i<points.Length;i++)
        {
            float t=i/(float)(points.Length-1),y=t-.5f;
            float radius=.51f*Mathf.Sin(t*Mathf.PI)*(1.08f-.22f*t);
            points[i]=new Vector2(Mathf.Max(0f,radius),y);
        }
        return Lathe("Natural egg shell",points,.018f,12);
    }

    public static Mesh WhitePad(bool poached,bool beaten=false)
    {
        Vector2[] points=poached?
            new[]{new Vector2(0,-.5f),new Vector2(.31f,-.5f),new Vector2(.46f,-.30f),
                new Vector2(.48f,-.02f),new Vector2(.44f,.24f),new Vector2(.29f,.42f),new Vector2(.001f,.48f)}:
            beaten?new[]{new Vector2(0,-.50f),new Vector2(.42f,-.50f),new Vector2(.47f,-.38f),
                new Vector2(.47f,-.16f),new Vector2(.42f,-.06f),new Vector2(.001f,-.045f)}:
            new[]{new Vector2(0,-.50f),new Vector2(.37f,-.50f),new Vector2(.45f,-.44f),
                new Vector2(.46f,-.27f),new Vector2(.40f,-.17f),new Vector2(.22f,-.12f),new Vector2(.001f,-.10f)};
        return Lathe(poached?"Poached white":beaten?"Omelette":"Spreading white",points,
            poached?.085f:.115f,2);
    }

    public static Mesh Yolk()
    {
        var points=new Vector2[13];
        points[0]=new Vector2(0f,-.5f);
        for(int i=1;i<points.Length;i++)
        {
            float t=(i-1f)/(points.Length-2f);
            points[i]=new Vector2(.5f*Mathf.Cos(t*Mathf.PI*.5f),-.50f+t);
        }
        return Lathe("Glossy yolk dome",points,0f,1,32);
    }

    public static Mesh Half()
    {
        var points=new Vector2[14];
        for(int i=0;i<points.Length-1;i++)
        {
            float t=i/(float)(points.Length-2);
            points[i]=new Vector2(.48f*Mathf.Sin(t*Mathf.PI*.5f),-.5f+t);
        }
        // Cut face flat at the upper plane.
        points[points.Length-1]=new Vector2(0,.5f);
        return Lathe("Half peeled egg",points,.012f,11);
    }

    public static Mesh Bowl()
    {
        // Outer bottom/wall, rolled rim, inner wall and concave bottom.
        return Lathe("Open mixing bowl",new[]{
            new Vector2(.001f,-.50f),new Vector2(.30f,-.50f),new Vector2(.39f,-.32f),
            new Vector2(.48f,.33f),new Vector2(.50f,.45f),new Vector2(.495f,.50f),
            new Vector2(.462f,.50f),new Vector2(.444f,.38f),new Vector2(.35f,-.21f),
            new Vector2(.27f,-.30f),new Vector2(.001f,-.30f)},0f,6);
    }
}
