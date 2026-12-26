using System;
using UnityEngine;

namespace VRRacing.Desktop
{
    // One small independent PCM bank per model. Attribution, licenses, sources
    // and edit intervals are in Docs/NEW_Desktop_R14_19/RECORDINGS.md.
    internal sealed class R158Samples
    {
        static readonly R158Samples[] cache=new R158Samples[12];
        readonly float[][] loops=new float[7][];
        R158Samples(byte[] data){
            if(data.Length<16||data[0]!='R'||data[1]!='1'||data[2]!='9'||data[3]!='P')
                throw new ArgumentException("Powertrain PCM header");
            int offset=4;
            for(int i=0;i<7;i++){
                if(offset+4>data.Length)throw new ArgumentException("Powertrain PCM header length");
                int count=BitConverter.ToInt32(data,offset);offset+=4;
                if(count<128||count>24000||offset+count*2>data.Length)
                    throw new ArgumentException("Powertrain PCM length");
                var samples=loops[i]=new float[count+1];
                for(int j=0;j<count;j++,offset+=2)
                    samples[j]=(short)(data[offset]|data[offset+1]<<8)*(1f/32768);
                samples[count]=samples[0]; // guard sample for linear interpolation
            }
        }
        public static R158Samples Fetch(int id){
            if((uint)id>=cache.Length)return null;
            if(cache[id]!=null)return cache[id];
            var t=Resources.Load<TextAsset>("R158Voice"+id.ToString("00"));
            if(!t){Debug.LogWarning("R158 missing motor recording "+id);return null;}
            try{return cache[id]=new R158Samples(t.bytes);}
            catch(ArgumentException ex){Debug.LogWarning("R158 sample fallback "+id+" "+ex.Message);return null;}
        }
        // NEW R14.23: a pre-cut mono loop for a nearby opponent. PCM includes
        // a guard sample for the player mixer that must not be played twice.
        public AudioClip RivalClip(int slot){
            float[] data=loops[1];
            var clip=AudioClip.Create("R163 passing engine "+slot,data.Length-1,1,24000,false);
            var samples=new float[data.Length-1];
            Array.Copy(data,samples,samples.Length);
            clip.SetData(samples,0);
            return clip;
        }
        float Scan(int i,ref float head,float delta){
            float[] a=loops[i];float size=a.Length-1;
            // A switch publishes the immutable bank and epoch separately.
            // A pending read head from the previous car may exceed this loop.
            if(head>=size)head=0;
            head+=delta;
            if(head>=size)head-=size;
            int n=(int)head;
            return a[n]+(a[n+1]-a[n])*(head-n);
        }
        // All seven read heads are private to the mixer, not this shared
        // bank. Idle, load, air and coast never reset at a throttle change.
        public struct Heads {
            public float idle,air,pipe,coast;
        }
        public void Detail(float r,float step,ref Heads p,out float idle,out float air,out float pipe,out float coast){
            idle=Scan(3,ref p.idle,step*(.90f+.46f*r));
            air=Scan(4,ref p.air,step*(.60f+.63f*r));
            pipe=Scan(5,ref p.pipe,step*(.50f+1.08f*r));
            coast=Scan(6,ref p.coast,step*(.48f+.80f*r));
        }
        // Read heads belong to the audio thread. Preserve phase even at zero
        // gain so that crossing a band boundary never restarts the recording.
        public float Sample(float r,float step,ref float low,ref float mid,ref float high){
            float a=Scan(0,ref low,step*(.88f+.92f*r));
            float b=Scan(1,ref mid,step*(.47f+1.18f*r));
            float c=Scan(2,ref high,step*(.31f+.93f*r));
            float w=Math.Min(1,Math.Max(0,(r-.09f)*2.83f));
            float q=Math.Min(1,Math.Max(0,(r-.51f)*2.55f));
            w=w*w*(3-2*w);q=q*q*(3-2*q);
            float blend=a+(b-a)*w;
            return (blend+(c-blend)*q)*(1+.62f*(w*(1-w)+q*(1-q)));
        }
    }
}
