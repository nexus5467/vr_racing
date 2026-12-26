"""Extract the tested audio-thread class verbatim and generate an isolated .NET console bench."""
from pathlib import Path
import sys
src=Path(sys.argv[1]).read_text('utf-8-sig')
code='using System;\nnamespace VRRacing.Desktop\n{\n'+src[src.index('    internal sealed class R161FlightNoise'):]
code+='''
class Bench
{
 static void Main(){
  System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
  Console.WriteLine("hz,channels,blocks,nonfinite,alloc_bytes,flight_rms,landing_rms,tail_rms,peak,reset_peak");
  foreach(int hz in new[]{44100,48000,96000})foreach(int ch in new[]{1,2,6}){
   var synth=new VRRacing.Desktop.R161FlightNoise{rate=hz};
   float[] data=new float[ch*512];
   for(int j=0;j<32;j++)synth.Render(data,ch);
   long allocated=0;int bad=0;
   int[] count=new int[3];double[] power=new double[3];
   float peak=0;
   int blocks=(int)Math.Ceiling(hz*1.7/512);
   int contact=(int)Math.Round(hz*.4/512);
   synth.reset++;synth.target=1;synth.release=1;synth.launch++;
   GC.GetAllocatedBytesForCurrentThread();
   for(int block=0;block<blocks;block++){
    if(block==contact){synth.target=0;synth.hit=1;synth.land++;}
    long a=GC.GetAllocatedBytesForCurrentThread();
    synth.Render(data,ch);
    allocated+=GC.GetAllocatedBytesForCurrentThread()-a;
    int band=block<contact?0:block<contact+hz*.17/512?1:block<blocks-8?-1:2;
    for(int j=0;j<data.Length;j++){
     if(!float.IsFinite(data[j]))bad++;
     if(ch>2 && j%ch>1){if(data[j]!=0)throw new ArithmeticException();continue;}
     peak=Math.Max(peak,Math.Abs(data[j]));
     if(band>=0){power[band]+=data[j]*data[j];count[band]++;}
    }
   }
   for(int j=0;j<3;j++)power[j]=Math.Sqrt(power[j]/count[j]);
   synth.reset++;synth.Render(data,ch);
   if(bad>0||allocated>0||peak>=1||power[0]<1e-4||power[1]<1e-4||power[2]>1e-4||synth.peak!=0)throw new ArithmeticException();
   Console.WriteLine($"{hz},{ch},{blocks},{bad},{allocated},{power[0]:F6},{power[1]:F6},{power[2]:E3},{peak:F6},{synth.peak:F6}");
  }
 }
}
'''
Path(sys.argv[2]).write_bytes(code.encode())
