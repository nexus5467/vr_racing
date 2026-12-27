using System.Collections.Generic;
using UnityEngine;

namespace VRRacing.Desktop
{
    // Main-thread events. Capture the original clock and frame immediately.
    // Defer formatting, stack traces and log I/O until the player quits.
    internal static class R161Trace
    {
        struct Sample
        {
            public string name;
            public int frame,count;
            public double now,start;
        }
        static readonly bool active=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-r160probe")>=0;
        static readonly List<Sample> samples;
        static bool quitting;
        static int drawFrame=-1;
        static double waveEnd;

        static R161Trace()
        {
            if(!active)return;
            samples=new List<Sample>(128);
            Application.quitting+=Flush;
        }

        internal static double Now=>active?Time.realtimeSinceStartupAsDouble:0;
        internal static void End(string name,double start,int count=0)
        {
            if(!active)return;
            var item=new Sample{name=name,now=Now,frame=Time.frameCount,start=start,count=count};
            if(quitting)Write(item);
            else samples.Add(item);
        }

        static void Write(Sample e)
        {
            Debug.Log(System.FormattableString.Invariant($"R161 EVENT {e.name} f={e.frame} real={e.now:F6} ms={(e.now-e.start)*1000:F3} count={e.count}"));
        }

        static void Flush()
        {
            quitting=true;
            Application.quitting-=Flush;
            foreach(var item in samples)Write(item);
            samples.Clear();
        }

        internal static void WaveLate(double gate)
        {
            if(!active||quitting)return;
            End("ocean.waveLate",gate);
            drawFrame=Time.frameCount;
            waveEnd=samples[samples.Count-1].now;
        }

        // Called only from the instrumented offscreen camera driver.
        internal static void BeforeProbeDraw()
        {
            if(drawFrame<0)return;
            if(drawFrame==Time.frameCount)End("ocean.waveDraw",waveEnd);
            drawFrame=-1;
        }
    }
}
