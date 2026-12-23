using System;
using UnityEngine;

namespace VRRacing.Desktop
{
    // Source-local EQ. Never attach to a listener or a shared effects object.
    [DisallowMultipleComponent]
    public sealed class R146Band : MonoBehaviour
    {
        internal enum Part { Combustion, Turbo, Harmonic, Electric, Other }
        internal AudioSource Source {get;private set;}
        internal Part Role {get;private set;}
        volatile float targetPitch=1, targetMix;
        volatile int rate;
        volatile Part mode;
        volatile int blocks;
        public int Blocks => blocks;
        readonly Delay[] delays=new Delay[8];
        float wet, pitch=1;
        Part current;
        struct Delay { public float x1,x2,y1,y2; }
        struct Bell
        {
            public float b0,b1,b2,a2;
            public static Bell At(float frequency,float q,float db,int sampleRate)
            {
                // Normalised peaking EQ. b1 equals a1 and DC gain is unity.
                double w=2*Math.PI*Math.Min(frequency,.46*sampleRate)/sampleRate;
                double a=Math.Pow(10,db/40.0);
                double alpha=Math.Sin(w)/(2*q);
                double d=1/(1+alpha/a);
                return new Bell{
                    b0=(float)((1+alpha*a)*d),b1=(float)(-2*Math.Cos(w)*d),
                    b2=(float)((1-alpha*a)*d),a2=(float)((1-alpha/a)*d)
                };
            }
        }

        internal void Bind(AudioSource source,Part role)
        {
            Source=source;
            Role=mode=role;
            rate=AudioSettings.outputSampleRate;
            targetPitch=Mathf.Clamp(source.pitch,.32f,2.6f);
            targetMix=0;
        }

        internal void Control(float amount)
        {
            targetPitch=Mathf.Clamp(Source.pitch,.32f,2.6f);
            targetMix=Mathf.Clamp01(amount);
        }

        void OnAudioFilterRead(float[] data,int channels)
        {
            // No Unity calls, locks, logging or allocations on the mixer thread.
            int hz=rate;
            if(hz<8000||channels<1||channels>delays.Length||data.Length==0)return;
            Part role=mode;
            if(role!=current||blocks==0){
                for(int i=0;i<delays.Length;i++)delays[i]=default;
                current=role; pitch=targetPitch; wet=0;
            }
            int frames=data.Length/channels;
            pitch+=(targetPitch-pitch)*(1-(float)Math.Exp(-55.0*frames/hz));
            Bell one,two;
            if(role==Part.Turbo){
                one=Bell.At(2748*pitch,1.65f,-9.6f,hz);
                two=Bell.At(8302*pitch,1.28f,-11f,hz);
            }else if(role==Part.Combustion){
                one=Bell.At(735*pitch,1.36f,-8.2f,hz);
                two=Bell.At(1790*pitch,.86f,-4.5f,hz);
            }else if(role==Part.Electric){
                one=Bell.At(660*pitch,2.3f,-5.2f,hz);
                two=Bell.At(1430*pitch,1.06f,-8.5f,hz);
            }else{
                one=Bell.At(420*pitch,1.27f,-4.4f,hz);
                two=Bell.At(806*pitch,1.12f,-6.8f,hz);
            }
            float desired=targetMix;
            float delta=(desired-wet)*(1-(float)Math.Exp(-25.0*frames/hz))/frames;
            for(int ch=0;ch<channels;ch++){
                var z=delays[ch];
                float amount=wet;
                for(int j=ch;j<data.Length;j+=channels){
                    float x=data[j];
                    float a=one.b0*x+z.x1;
                    z.x1=one.b1*(x-a)+z.x2;
                    z.x2=one.b2*x-one.a2*a;
                    float b=two.b0*a+z.y1;
                    z.y1=two.b1*(a-b)+z.y2;
                    z.y2=two.b2*a-two.a2*b;
                    amount+=delta;
                    data[j]=x+(b-x)*amount;
                }
                if(Math.Abs(z.x1)+Math.Abs(z.x2)+Math.Abs(z.y1)+Math.Abs(z.y2)<1e-20f)z=default;
                delays[ch]=z;
            }
            wet+=delta*frames;
            blocks++;
        }
    }
}
