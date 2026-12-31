using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.60. Only the station coordinate repeats. The car, its tyres
    // and the driver's tracking origin cross one physical seam every lap.
    internal static class R200Circuit
    {
        internal const float Lap=1700;
        internal const int Count=850;
        const int Half=Count/2,Anchor=620;
        static Vector3[] ring;
        static float[] limits;
        static int Wrap(int i)=>(i%Count+Count)%Count;
        internal static float Gap(float delta)=>delta-Lap*Mathf.Floor(delta/Lap+.5f);
        internal static int LapAt(float station)=>Mathf.Clamp(
            Mathf.FloorToInt((station-R198Desert.StartAt)/Lap)+1,1,R200Event.Laps);
        internal static Vector2 Preview(float normalized){
            Build();
            var p=ring[Mathf.RoundToInt(Mathf.Clamp01(normalized)*Count)];
            return new Vector2(p.x,-p.z);
        }
        internal static Vector3[] Populate(Vector3[] points,float[] speeds,float[] slopes){
            Build();
            // Stage 1 has a 16 m lead-in for the last row of the starting grid.
            // A few more samples after the finish support braking and lookahead.
            for(int k=612;k<3445;k++){
                int j=Wrap(k-Anchor);
                points[k]=ring[j];speeds[k]=limits[j];slopes[k]=0;
            }
            return ring;
        }
        static float Heading(float t)=>t-.46f*Mathf.Sin(2*t)+.08f*Mathf.Sin(4*t)
            +.14f*Mathf.Sin(6*t)-.13f*Mathf.Cos(4*t)+.09f*Mathf.Cos(8*t);
        static float Height(float t)=>5.6f*Mathf.Sin(t)-1.6f*Mathf.Sin(3*t)-.16f*Mathf.Sin(5*t);
        static void Build(){
            if(ring!=null)return;
            var p=new Vector3[Count+1];
            limits=new float[Count];
            float step=2*Mathf.PI/Count,phase=step*42,yaw=Heading(phase);
            // The heading advances by pi every 850 m. Use point symmetry so
            // both joins share the exact centreline and grade at float precision.
            for(int i=1;i<=Half;i++){
                float t=i*step;
                float angle=Heading(phase+t-step*.5f)-yaw;
                float y=Height(t),dy=y-p[i-1].y;
                float run=Mathf.Sqrt(4-dy*dy);
                p[i]=new Vector3(p[i-1].x+Mathf.Sin(angle)*run,y,p[i-1].z+Mathf.Cos(angle)*run);
            }
            for(int i=1;i<=Half;i++)p[i+Half]=p[Half]-p[i];
            // Ten metre chords reject float noise. Apply a braking envelope
            // backwards through the seam twice before any car enters the track.
            for(int i=0;i<Count;i++){
                Vector3 a=p[i]-p[Wrap(i-5)],b=p[Wrap(i+5)]-p[i];
                float bend=Vector3.Angle(a,b)*Mathf.Deg2Rad*.1f;
                limits[i]=Mathf.Clamp(Mathf.Sqrt(7.3f/Mathf.Max(.001f,bend)),24,46);
            }
            for(int i=Count*2-1;i>=0;i--){
                float next=limits[Wrap(i+1)];
                limits[Wrap(i)]=Mathf.Min(limits[Wrap(i)],Mathf.Sqrt(next*next+22));
            }
            var origin=new Vector3(7150,141,-3650);
            for(int i=0;i<=Count;i++)p[i]+=origin;
            ring=p;
        }
    }
}
