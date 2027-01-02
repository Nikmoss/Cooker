using System;
using UnityEngine;

static class Program
{
    static int checks;
    static void Check(bool test,string name)
    {
        if (!test) throw new Exception("FAIL: "+name);
        checks++;
        Console.WriteLine("PASS: "+name);
    }

    static void Main()
    {
        Vector3 origin = new Vector3(.6f,.46f,0);
        Vector3 velocity = new Vector3(.285f,-.078f,0);
        Check(PourTrajectory.TryLand(origin,velocity,.09f,out Vector3 hit,out float t),
            "normal game lift resolves a ballistic impact");
        Check(t>.2f && t<.35f,"travel time is physically downward and short");
        Check(Math.Abs(hit.x-(origin.x+velocity.x*t))<.000001f && hit.y==.09f,"impact keeps exact displaced XZ and surface Y");
        Check(Math.Abs(PourTrajectory.Position(origin,velocity,t).y-.09f)<.000001f,
            "arc formula and deposited endpoint coincide");
        Vector3 mid=PourTrajectory.Position(origin,velocity,t*.5f);
        Check(mid.y<origin.y && mid.y>hit.y,"curve is strictly descending");
        Check(mid.y>(origin.y+hit.y)*.5f,"gravity produces a curve, not a straight centre line");
        Check(PourTrajectory.TryLand(origin,velocity,.25f,out var higher,out float fast) &&
            fast<t && higher.x<hit.x,"higher local body of liquid shortens the flight");
        Check(!PourTrajectory.TryLand(origin,velocity,.46f,out _,out _),
            "mouth cannot pour from inside the liquid surface");
        Check(!PourTrajectory.TryLand(origin,velocity,.459f,out _,out _),
            "nearly submerged mouth is invalid");
        Check(!PourTrajectory.TryLand(origin,new Vector3(.1f,.02f,0),.09f,out _,out _),
            "upward-facing spout is invalid");
        Check(!PourTrajectory.TryLand(new Vector3(0,20,0),velocity,0,out _,out _),
            "unbounded long trajectory is invalid");
        Check(!PourTrajectory.TryLand(origin,velocity,float.NaN,out _,out _),
            "invalid sampled surface cannot generate NaN impact");
        Check(PourTrajectory.TryLand(origin,new Vector3(0,-.3f,0),.09f,out Vector3 straight,out _) &&
            straight.x==origin.x && straight.z==origin.z,"vertical descending launch remains supported");
        Console.WriteLine($"Pour trajectory: {checks}/{checks} checks passed");
    }
}
