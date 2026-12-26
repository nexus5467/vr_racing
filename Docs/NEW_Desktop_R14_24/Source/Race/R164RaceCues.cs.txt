using UnityEngine;
namespace VRRacing.Desktop
{
    // Small mechanical clicks and filtered air bursts, centred in both ears.
    internal sealed class R164RaceCues
    {
        readonly AudioSource src;
        readonly AudioClip[] clips=new AudioClip[3];
        readonly R09Soundscape mix;
        public int Count{get;private set;}
        public R164RaceCues(Transform owner){
            mix=Object.FindObjectOfType<R09Soundscape>();
            src=new GameObject("Race status").AddComponent<AudioSource>();
            src.transform.SetParent(owner,false);
            src.playOnAwake=false;src.spatialBlend=0;src.dopplerLevel=0;
            const int hz=24000;
            uint seed=164;
            for(int i=0;i<3;i++){
                int n=i==0?3264:5568;
                float[] data=new float[n];
                float lo=0,hi=0;
                for(int j=0;j<n;j++){
                    float t=(float)j/n;
                    seed=unchecked(1664525u*seed+1013904223u);
                    float r=i==0?.56f:i==1?.15f+t*.71f:.55f-t*.45f;
                    hi+=(seed*(2f/uint.MaxValue)-1-hi)*r;
                    lo+=(hi-lo)*r*.41f;
                    float click=Mathf.Max(0,1-45*Mathf.Abs(t-.028f));
                    if(i==0)click+=Mathf.Max(0,1-27*Mathf.Abs(t-.42f))*.67f;
                    float air=Mathf.Min(1,t*8)*(1-t)*(1-t);
                    data[j]=Mathf.Clamp((hi-lo)*(click+air)*(i==2?1.41f:1),-1,1);
                }
                clips[i]=AudioClip.Create("R164 event "+i,n,1,hz,false);
                clips[i].SetData(data,0);
            }
        }
        public void Play(int kind){
            float fx=mix?mix.FXLevel:.53f;
            if(!src||fx<=0||AudioListener.pause)return;
            src.volume=fx*.39f;src.clip=clips[kind];src.Play();Count++;
        }
        public void Dispose(){
            if(src)Object.Destroy(src.gameObject);
            foreach(var c in clips)if(c)Object.Destroy(c);
        }
    }
}
