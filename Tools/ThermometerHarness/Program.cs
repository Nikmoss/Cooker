using static ThermometerPolicy;
int count=0,passed=0;
void Check(bool ok,string label){ count++;if(ok)passed++;Console.WriteLine($"{(ok?"PASS":"FAIL")} {label}"); }
var missing=ThermometerReading.Missing(ThermometerTarget.Vessel,"Empty bowl","No modeled contents");
Check(!missing.Available,"empty vessel has no reading");
Check(float.IsNaN(missing.Primary)&&float.IsNaN(missing.Surface)&&float.IsNaN(missing.PanBody),"absent fields are not fabricated ambient");
var food=new ThermometerReading(ThermometerTarget.Food,"Rested steak","Core",43.8f,
    "actual contact",surface:51.2f,peakCore:62.1f);
Check(food.Available&&food.Primary==43.8f,"live core is distinct and available");
Check(food.Surface==51.2f&&food.PeakCore==62.1f,"surface and irreversible peak kept separately");
var pan=new ThermometerReading(ThermometerTarget.Pan,"Pot","Water",96.2f,
    "local liquid",panBody:141.5f,water:96.2f);
Check(pan.Primary!=pan.PanBody&&pan.Water==pan.Primary,"body heat is not labeled liquid");
Check(float.IsNaN(pan.Fat)&&float.IsNaN(pan.Mixture),"absent local phase not advertised");
var ovenProbe=new ThermometerReading(ThermometerTarget.Oven,"Oven","Outer casing",45f,"separate",
    ovenAir:175f,ovenTray:153f);
Check(ovenProbe.Primary==45f&&ovenProbe.OvenAir==175f&&ovenProbe.OvenTray==153f,
    "actual casing, chamber and tray remain independent");
Check(float.IsNaN(food.OvenAir)&&float.IsNaN(food.OvenTray),"no fake oven reading on ordinary food");
Check(!Finite(float.NaN)&&!Finite(float.PositiveInfinity)&&!Finite(float.NegativeInfinity),"invalid numeric temperatures rejected");
Check(Finite(-4.5f)&&Finite(0),"cold valid temperatures retained");
Check(BelowProbe(.31f,.27f),"probe above deep liquid may read");
Check(!BelowProbe(.15f,.27f),"immersed handle cannot measure upward");
Check(!BelowProbe(.27f,.27f),"surface too close to probe");
Check(Celsius(43.8f)=="43.8°C"&&Celsius(float.NaN)=="—","consistent Celsius labels");
Check(Digits(float.NaN)=="---","LCD doesn't fake missing temperature");
Check(Digits(7)=="  7"&&Digits(101)=="101","three-digit actual reading");
Check(Digits(-5)==" -5"&&Digits(0)=="  0","cold negative and zero LCD readings");
Check(Digits(2500)=="999"&&Digits(-1000)=="-99","bounded digital cell count");
Check(Segments('8')==127&&Segments(' ') ==0&&Segments('-')==64,"digit, blank and dash");
foreach(char digit in "0123456789")Check(Segments(digit)>0&&Segments(digit)<=127,$"valid segment mask {digit}");
Console.WriteLine($"Thermometer policy: {passed}/{count} checks passed");
return passed==count?0:1;
