using System;

// Compressed kitchen-time model; actual chamber air, metal rack and outer
// casing are distinct state. Setpoint is a command, never a measured value.
public sealed class OvenThermalState
{
    public const float Ambient=20f;
    static readonly float[] presets={100f,140f,180f,220f};
    public int PresetIndex {get;private set;}=2;
    public bool Powered {get;private set;}
    public float Setpoint=>presets[PresetIndex];
    public float Air {get;private set;}=Ambient;
    public float Tray {get;private set;}=Ambient;
    public float Casing {get;private set;}=Ambient;
    public float HeaterLevel=>Powered?Unit((Setpoint-Air)/25f):0f;

    public void TogglePower()=>Powered=!Powered;
    public void CyclePreset()=>PresetIndex=(PresetIndex+1)%presets.Length;
    public static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    public static float Unit(float value)=>Math.Max(0f,Math.Min(1f,value));
    static float Lerp(float a,float b,float t)=>a+(b-a)*Unit(t);
    static float Approach(float value,float target,float rate,float dt)
        =>target+(value-target)*(float)Math.Exp(-Math.Max(0f,rate)*Math.Max(0f,dt));

    // Door aperture describes the actual animated door; tray extension is
    // independent because the door opens before the tray can slide out.
    public void Advance(float dt,float doorAperture,float trayExtension)
    {
        if(!Finite(dt)||!Finite(doorAperture)||!Finite(trayExtension)||dt<=0f)return;
        float door=Unit(doorAperture),extension=Unit(trayExtension);
        // Small bounded integration steps preserve the chamber/rack lag
        // over normal frame rates and occasional long simulation frames.
        int count=(int)Math.Max(1f,Math.Min(400f,Math.Ceiling(dt/.05f)));
        float step=dt/count;
        for(int i=0;i<count;i++)
        {
            // Opening loses hot air rapidly, even with the heater on.
            float target=Powered?Ambient+(Setpoint-Ambient)*(1f-.62f*door):Ambient;
            float rate=Powered?Lerp(.108f,.215f,door):Lerp(.029f,.245f,door);
            Air=Approach(Air,target,rate,step);
            // The metal rack lags chamber air and stays warm on extension.
            float rackTarget=Lerp(Air,Ambient,extension);
            float rackRate=Lerp(.075f,.038f,extension);
            Tray=Approach(Tray,rackTarget,rackRate,step);
            // Insulated casing is separate from the chamber reading.
            Casing=Approach(Casing,Ambient+(Air-Ambient)*.23f,.028f,step);
        }
    }

    // Signed exchange: positive energy drawn by food cools the relevant
    // reservoir; negative energy from hotter food warms it. When the tray
    // is extended, exposed food exchanges with room air, not the chamber.
    public void AccountExchange(float airJoules,float trayJoules,bool exposed)
    {
        if(!Finite(airJoules)||!Finite(trayJoules))return;
        Tray=Math.Max(-5f,Math.Min(260f,Tray-trayJoules/530f));
        if(!exposed)Air=Math.Max(-5f,Math.Min(260f,Air-airJoules/2200f));
    }
}

public static class OvenMotionPolicy
{
    public const float DoorSeconds=.38f,TraySeconds=.46f;
    public const float FootprintTolerance=.003f;
    public static bool Fits(float centerX,float centerZ,float halfX,float halfZ,float bottom,float top,
        float trayHalfX,float trayHalfZ,float trayTop,float ceiling)
        =>OvenThermalState.Finite(centerX)&&OvenThermalState.Finite(centerZ)&&
          OvenThermalState.Finite(halfX)&&OvenThermalState.Finite(halfZ)&&
          OvenThermalState.Finite(bottom)&&OvenThermalState.Finite(top)&&
          halfX>=0f&&halfZ>=0f&&top>=bottom&&trayHalfX>0f&&trayHalfZ>0f&&ceiling>trayTop&&
          Math.Abs(centerX)+halfX<=trayHalfX+FootprintTolerance&&
          Math.Abs(centerZ)+halfZ<=trayHalfZ+FootprintTolerance&&
          bottom>=trayTop-.025f&&top<=ceiling-FootprintTolerance;

    public static float Smooth(float value)
    {float t=OvenThermalState.Unit(value);return t*t*(3f-2f*t);}

    // One monotonically increasing progress: door opens first, then the
    // tray moves. Reversing it moves the tray in before closing the door.
    public static void Fractions(float progress,out float door,out float tray)
    {
        float p=OvenThermalState.Unit(progress),split=DoorSeconds/(DoorSeconds+TraySeconds);
        door=Smooth(p/split);tray=Smooth((p-split)/(1f-split));
    }
}
