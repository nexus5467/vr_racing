param([Parameter(Mandatory=$true)][string]$ProjectAssets,[string]$Overlay)
$ErrorActionPreference='Stop'
if(!$Overlay){$Overlay=$ProjectAssets}
$audio=[IO.File]::ReadAllText((Resolve-Path -LiteralPath "$Overlay/NEW_R10/Runtime/R157Powertrain.cs").Path)
$sample=[IO.File]::ReadAllText((Resolve-Path -LiteralPath "$ProjectAssets/NEW_R10/Runtime/R158Samples.cs").Path)
$part=$audio.Substring($audio.IndexOf('internal sealed class R157Synth'))
$bank=$sample.Substring($sample.IndexOf('readonly float[][] loops='),$sample.IndexOf('public static R158Samples Fetch')-$sample.IndexOf('readonly float[][] loops='))
$bank=$bank.Replace('R158Samples(byte[] data)','internal R158Samples(byte[] data)')
$source='using System; using System.IO; namespace VRRacing.Desktop {internal sealed class R158Samples { '+$bank+$sample.Substring($sample.IndexOf('float Scan(int i,'))+' namespace VRRacing.Desktop {'+$part
$test=@'
namespace VRRacing.Desktop {
 public static class Test186 {
  public static string Run(string folder){
   int n=0,blocks=0;
   double peak=0,shiftMax=0,windMax=0,reduce=0,excess=0,air=0,pipe=0,lift=0,quiet=0;
   foreach(int rate in new[]{24000,48000,96000}){
    for(int slot=0;slot<12;slot++){
     var bus=new R157Synth();
     bus.Bank=new R158Samples(File.ReadAllBytes(Path.Combine(folder,"R158Voice"+slot.ToString("00")+".bytes")));
     bus.Model=slot;bus.Rate=rate;bus.Epoch++;bus.Rpm=950;bus.Gain=.57f;
     bus.Speed=bus.RoadSpeed=bus.Load=bus.Rev=bus.Cabin=bus.Tunnel=bus.Brake=bus.Pan=bus.Boost=0;
     bus.Track=bus.Impact=bus.Width=bus.Material=0;bus.Gear=1;
     var pair=new float[1024];
     float moving=0,tr=0,wh=0,tail=0,coast=0,compression=0,ev=0;
     for(int i=0;i<96;i++){
      if(i==12){bus.Load=1;bus.Rpm=6200;bus.Boost=.82f;bus.Rev=.79f;bus.Speed=bus.RoadSpeed=54;bus.Track=.14f;}
      if(i==27){bus.Gear=3;bus.ShiftStrength=.84f;bus.Shift++;bus.Pan=.51f;}
      if(i==40){bus.Tunnel=.9f;bus.Cabin=1;bus.Rpm=8700;bus.Rev=.98f;bus.Impact=.73f;}
      if(i==53){bus.Load=.01f;bus.Brake=.87f;bus.Pop++;bus.Width=.51f;}
      if(i==69){bus.Cabin=0;bus.Gear=2;bus.Rpm=4300;bus.Rev=.69f;bus.Load=1;bus.Shift++;}
      if(i==80)bus.Gain=9; // forced overload, never a gameplay target
      bus.Render(pair,2);
      if(i<12)quiet=Math.Max(quiet,bus.WindRms);
      if(i<80){peak=Math.Max(peak,bus.Peak);reduce=Math.Max(reduce,bus.DriveCompression);}
      if(i>=80){excess=Math.Max(excess,bus.Peak);compression=Math.Max(compression,bus.DriveCompression);}
      tr=Math.Max(tr,bus.ShiftRms);moving=Math.Max(moving,bus.WindRms);
      wh=Math.Max(wh,bus.AirRms);tail=Math.Max(tail,bus.PipeRms);
      coast=Math.Max(coast,bus.CoastRms);ev=Math.Max(ev,bus.LoadRise);
      if(float.IsNaN(bus.Peak)||float.IsNaN(bus.Rms)||bus.Peak>.82001f)throw new Exception("bad level");
      blocks++;
     }
     if(quiet!=0||!(moving>0&&wh>0&&tail>0&&coast>0&&ev>0)||(slot==2?tr!=0:tr<=0)||compression<=0)
       throw new Exception("layer error "+rate+"/"+slot);
     shiftMax=Math.Max(shiftMax,tr);windMax=Math.Max(windMax,moving);n++;
     air=Math.Max(air,wh);pipe=Math.Max(pipe,tail);lift=Math.Max(lift,coast);
    }
   }
   return FormattableString.Invariant($"cases={n} blocks={blocks} peak={peak:F5} normalReduction={reduce:F5} overloadPeak={excess:F5} idleWind={quiet:F5} wind={windMax:F5} shift={shiftMax:F5} air={air:F5} pipe={pipe:F5} coast={lift:F5}");
  }
 }
}
'@
Add-Type -TypeDefinition ($source+[Environment]::NewLine+$test)
[VRRacing.Desktop.Test186]::Run((Resolve-Path -LiteralPath "$ProjectAssets/NEW_R10/Resources").Path)
