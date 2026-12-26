using UnityEngine;

namespace VRRacing.Desktop
{
    // Probe runs only. No per-frame logging in normal PC or XR play.
    internal static class R161Trace
    {
        static readonly bool active=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-r160probe")>=0;
        internal static double Now=>active?Time.realtimeSinceStartupAsDouble:0;
        internal static void End(string name,double start,int count=0)
        {
            if(!active)return;
            double now=Now;
            Debug.Log(System.FormattableString.Invariant($"R161 EVENT {name} f={Time.frameCount} real={now:F6} ms={(now-start)*1000:F3} count={count}"));
        }
    }
}
