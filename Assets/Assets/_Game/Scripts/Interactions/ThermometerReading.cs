using System;
using System.Globalization;

// A read-only presentation snapshot. Absent model values are NaN, never a
// fabricated 20 C. The live core and irreversible peak are separate.
public enum ThermometerTarget { None, Food, Egg, Pan, Vessel, Unsupported, Oven }
public readonly struct ThermometerReading
{
    public readonly ThermometerTarget Kind;
    public readonly string Name,PrimaryLabel,Note;
    public readonly float Primary,Surface,PeakCore,PanBody,Water,Fat,Mixture,OvenAir,OvenTray;
    public bool Available=>ThermometerPolicy.Finite(Primary);
    public ThermometerReading(ThermometerTarget kind,string name,string primaryLabel,float primary,
        string note="",float surface=float.NaN,float peakCore=float.NaN,float panBody=float.NaN,
        float water=float.NaN,float fat=float.NaN,float mixture=float.NaN,
        float ovenAir=float.NaN,float ovenTray=float.NaN)
    {
        Kind=kind;Name=name;PrimaryLabel=primaryLabel;Primary=primary;Note=note;
        Surface=surface;PeakCore=peakCore;PanBody=panBody;Water=water;Fat=fat;Mixture=mixture;OvenAir=ovenAir;OvenTray=ovenTray;
    }
    public static ThermometerReading Missing(ThermometerTarget kind,string name,string note)
        =>new ThermometerReading(kind,name,"",float.NaN,note);
}

public static class ThermometerPolicy
{
    public static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    public static bool BelowProbe(float origin,float surface,float minimumGap=.018f)
        =>Finite(origin)&&Finite(surface)&&origin-surface>=minimumGap;
    public static string Celsius(float value)=>Finite(value)?value.ToString("0.0",CultureInfo.InvariantCulture)+"°C":"—";
    // Three seven-segment cells, blank when there is no real reading. The
    // digital face reports the same current quantity as the detailed HUD.
    public static string Digits(float value)
    {
        if(!Finite(value))return "---";
        return ((int)Math.Round(Math.Max(-99f,Math.Min(999f,value)))).ToString(CultureInfo.InvariantCulture).PadLeft(3,' ');
    }
    // Segment bits: top, upper-right, lower-right, bottom, lower-left,
    // upper-left, middle. Space uses none; dash only the middle.
    public static int Segments(char c)=>c switch {
        '0'=>63,'1'=>6,'2'=>91,'3'=>79,'4'=>102,'5'=>109,'6'=>125,'7'=>7,'8'=>127,'9'=>111,'-'=>64,_=>0
    };
}
