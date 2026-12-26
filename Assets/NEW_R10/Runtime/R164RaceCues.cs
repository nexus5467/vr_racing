using UnityEngine;
namespace VRRacing.Desktop
{
    // Small mechanical clicks and filtered air bursts, centred in both ears.
    internal sealed class R164RaceCues
    {
        readonly AudioSource src;
        readonly AudioClip[] clips=new AudioClip[5];
        readonly R09Soundscape mix;
        public int Reds{get;private set;}
        public int Greens{get;private set;}
        public int Finishes{get;private set;}
        public int Count{get;private set;}
        public R164RaceCues(Transform owner){
            mix=Object.FindObjectOfType<R09Soundscape>();
            src=new GameObject("Race status").AddComponent<AudioSource>();
            src.transform.SetParent(owner,false);
            src.playOnAwake=false;src.spatialBlend=0;src.dopplerLevel=0;
            const int hz=24000;
            uint seed=164;
            for(int i=0;i<5;i++){
                int n=i==0?8460:i==3?4240:i==4?15840:5568;
                float[] data=new float[n];
                float lo=0,hi=0,phase=0;
                for(int j=0;j<n;j++){
                    float t=(float)j/n;
                    seed=unchecked(1664525u*seed+1013904223u);
                    float r=i==4?.18f+.37f*(1-t):i==0?.56f:i==1?.15f+t*.71f:.55f-t*.45f;
                    hi+=(seed*(2f/uint.MaxValue)-1-hi)*r;
                    lo+=(hi-lo)*r*.41f;
                    float click=Mathf.Max(0,1-45*Mathf.Abs(t-.028f));
                    if(i==0)click+=Mathf.Max(0,1-27*Mathf.Abs(t-.42f))*.67f;
                    float air=Mathf.Min(1,t*8)*(1-t)*(1-t);
                    float value=(hi-lo)*(click+air)*(i==2?1.41f:1);
                    if(i==0||i==3){
                        // Repeated red-light buzzer, then a longer bright release.
                        float hzNow=(i==0?1160:670)*(1-.035f*t);
                        phase+=hzNow*(2*Mathf.PI/hz);
                        float edge=Mathf.Min(1,t*42)*Mathf.Min(1,(1-t)*5);
                        float pulse=Mathf.Sin(phase)+.13f*Mathf.Sin(phase*2.03f);
                        value=(edge*(.33f-.14f*t)*pulse+click*(hi-lo)*.62f);
                    }else if(i==4){
                        // Pneumatic release under the existing trackside finish bell.
                        float rush=Mathf.Min(1,t*24)*(1-t)*(1-t);
                        value=(hi-lo)*rush*1.7f+lo*rush*.82f+click*hi*.53f;
                    }
                    data[j]=Mathf.Clamp(value,-1,1);
                }
                clips[i]=AudioClip.Create("R165 race cue "+i,n,1,hz,false);
                clips[i].SetData(data,0);
            }
        }
        public void Play(int kind){
            float fx=mix?mix.FXLevel:.53f;
            if(!src||fx<=0||AudioListener.pause)return;
            src.volume=fx*(kind==4?.52f:kind==3?.50f:kind==0?.59f:.39f);
            src.clip=clips[kind];src.Play();Count++;
            if(kind==0)Greens++;
            if(kind==3)Reds++;
            if(kind==4)Finishes++;
        }
        public void Dispose(){
            if(src)Object.Destroy(src.gameObject);
            foreach(var c in clips)if(c)Object.Destroy(c);
        }
    }
}
