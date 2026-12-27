using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    // NEW R14.31. One immutable mechanism, bent onto the measured windshield
    // in the vertex stage. No transforms updated per link, no extra camera.
    public sealed class R171Wipers
    {
        public static R171Wipers Current {get;private set;}
        public int Blades {get;private set;}
        public int Triangles {get;private set;}
        public int Reversals {get;private set;}
        public bool Refracting {get;private set;}
        public float DriveVolume=>motor&&motor.isPlaying?motor.volume:0;
        public float LipVolume=>lip&&lip.isPlaying?lip.volume:0;
        static readonly int Colour=Shader.PropertyToID("_R171Pane");
        readonly R09Soundscape mix;
        readonly XrViewDirector view;
        MeshRenderer arms;
        Material finish;
        Mesh mesh;
        AudioSource motor,lip;
        AudioClip drive,rubber;
        bool moving;
        int turns;
        float fade;
        UniversalAdditionalCameraData capture;
        CameraOverrideOption saved;

        // x is pane u. y,z use basis 1 v v² v³ v⁴ u² u²v u²v² u⁴.
        // Fitted to R144Sides, or the 812's separate double shell.
        static float[] Calibration(int id)
        {
            switch(id){
                case 0 : return new float[]{0.8280000f,0.4484306f,-0.0000004f,0.0000007f,-0.0000004f,0f,0f,0f,0f,0.6821383f,-0.3824247f,-1.8560172f,2.4337014f,-1.2153704f,-0.1493947f,-0.2775106f,0.1248316f,-0.2683042f};
                case 1 : return new float[]{0.9950781f,0.4648455f,-0.0888094f,0.1735702f,-0.1753058f,-0.1036529f,-0.0029026f,0.0391638f,-0.0003956f,0.6089297f,-0.8859839f,-0.0429891f,0.0840186f,-0.0848584f,-0.0501737f,-0.0014049f,0.0189573f,-0.0001916f};
                case 3 : return new float[]{0.9666430f,0.4336687f,-0.0678345f,0.1073769f,-0.0840577f,-0.1001409f,-0.0044882f,0.0250935f,-0.0007161f,0.9023482f,-0.9016706f,-0.0299251f,0.0473693f,-0.0370823f,-0.0441780f,-0.0019802f,0.0110703f,-0.0003159f};
                case 4 : return new float[]{0.7390786f,0.3483558f,-0.1222950f,0.1534475f,-0.0751379f,-0.1070254f,-0.0025785f,0.0174257f,0.0044555f,1.2086392f,-0.9386944f,-0.0385560f,0.0483774f,-0.0236887f,-0.0337414f,-0.0008131f,0.0054939f,0.0014049f};
                case 6 : return new float[]{0.9314829f,0.4962407f,0.0614578f,-0.0172772f,-0.0490621f,-0.1360573f,-0.0742106f,0.0960429f,0.0016511f,0.9067278f,-0.8684085f,0.0367438f,-0.0103301f,-0.0293322f,-0.0813441f,-0.0443679f,0.0574207f,0.0009871f};
                case 7 : return new float[]{0.9616474f,0.4870594f,-0.0682184f,0.0292870f,-0.0296762f,-0.1228929f,0.0183689f,0.0195262f,-0.0027296f,0.8746576f,-0.8757494f,-0.0323765f,0.0138993f,-0.0140842f,-0.0583252f,0.0087178f,0.0092674f,-0.0012955f};
                case 9 : return new float[]{0.8751084f,0.3816614f,0.0925947f,-0.0623749f,-0.0454975f,-0.1166531f,-0.0594318f,0.0870546f,0.0037507f,0.8137987f,-0.9245157f,0.0403963f,-0.0272141f,-0.0198468f,-0.0508903f,-0.0259275f,0.0379780f,0.0016362f};
                case 10 : return new float[]{0.7390777f,0.3483555f,-0.1222934f,0.1534451f,-0.0751369f,-0.1070254f,-0.0025787f,0.0174260f,0.0044556f,1.2085823f,-0.9386946f,-0.0385549f,0.0483759f,-0.0236880f,-0.0337414f,-0.0008131f,0.0054940f,0.0014048f};
                case 12 : return new float[]{0.8751170f,0.3815529f,0.0930000f,-0.0629619f,-0.0452080f,-0.1166365f,-0.0594806f,0.0870998f,0.0037359f,0.8138025f,-0.9245626f,0.0405711f,-0.0274669f,-0.0197221f,-0.0508827f,-0.0259489f,0.0379978f,0.0016299f};
                case 13 : return new float[]{0.9152376f,0.4907169f,0.0927800f,-0.2589005f,0.1569704f,-0.1661881f,0.1090135f,-0.1137188f,0.0213434f,0.8694082f,-0.8714073f,0.0507388f,-0.1415866f,0.0858433f,-0.0908863f,0.0596180f,-0.0621913f,0.0116722f};
                case 15 : return new float[]{0.9202378f,0.4774214f,0.1705080f,-0.4930230f,0.3191563f,-0.1431705f,-0.1147314f,0.1844680f,0.0442469f,0.9121664f,-0.8788060f,0.0960145f,-0.2776248f,0.1797189f,-0.0806210f,-0.0646061f,0.1038756f,0.0249159f};
                case 17 : return new float[]{1.1225222f,0.7473973f,-0.1568450f,0.3087102f,-0.3260832f,-0.0614135f,-0.0892770f,0.1594782f,-0.1100655f,0.8913672f,-0.6669065f,-0.1564972f,0.3080234f,-0.3253543f,-0.0612765f,-0.0890786f,0.1591224f,-0.1098218f};
                default:return null;
            }
        }
        internal R171Wipers(Transform parent,XrViewDirector director,int id,float width,float height)
        {
            view=director;
            Current=this;
            mix=Object.FindObjectOfType<R09Soundscape>();
            var data=Calibration(id);
            var shader=Resources.Load<Shader>("R171Wiper");
            if(data==null||!shader||!shader.isSupported)return;
            if(id==0)foreach(var f in parent.GetComponentsInChildren<MeshFilter>(true))
                if(f.name=="windshield_car"||f.sharedMesh&&f.sharedMesh.name=="windshield_car"){parent=f.transform;break;}
            float hand=id==13||id==15?-1:1;
            bool mono=id==4||id==10;
            Blades=mono?1:2;
            float radius=mono?width*.721f:Mathf.Min(height*.94f,width*.536f);
            float rise=height>=1.04f?.13f:.08f;
            Vector4 first=id==0?new Vector4(-.061f,.018f,.703f,.11f):
                new Vector4((mono?.157f:-.013f)*width,.008f,radius,.086f);
            Vector4 second=id==0?new Vector4(.565f,.015f,.703f,.11f):
                new Vector4(.432f*width,.008f,radius*.909f,.096f);
            var go=new GameObject("R171 articulated blades"){layer=parent.gameObject.layer};
            go.transform.SetParent(parent,false);
            mesh=Hardware(Blades,id==17);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            arms=go.AddComponent<MeshRenderer>();
            finish=new Material(shader){name="R171 graphite linkage"};
            arms.sharedMaterial=finish;arms.allowOcclusionWhenDynamic=false;
            arms.shadowCastingMode=ShadowCastingMode.Off;
            arms.receiveShadows=false;arms.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            arms.lightProbeUsage=LightProbeUsage.Off;arms.reflectionProbeUsage=ReflectionProbeUsage.Off;
            finish.SetVector("_First",first);finish.SetVector("_Second",second);
            finish.SetVector("_Stroke",new Vector4(id==0?1.34f:1.49f+rise,id==0?1.34f:1.27f+rise,hand,id==0?1:0));
            for(int i=0;i<2;i++){
                int j=9*i;
                finish.SetVector(i==0?"_Ya":"_Za",new Vector4(data[j],data[j+1],data[j+2],data[j+3]));
                finish.SetVector(i==0?"_Yb":"_Zb",new Vector4(data[j+4],data[j+5],data[j+6],data[j+7]));
            }
            finish.SetVector("_End",new Vector4(data[8],data[17],id==0?.012f:id>=13?.009f:.003f,0));
            var pivot=new GameObject("R171 spindle audio").transform;
            pivot.SetParent(go.transform,false);
            pivot.localPosition=new Vector3(first.x*hand,data[0],data[9]);
            drive=Sound(false);rubber=Sound(true);
            motor=Speaker(pivot,drive,true);lip=Speaker(pivot,rubber,false);
            RenderPipelineManager.beginCameraRendering+=Before;
        }
        static AudioSource Speaker(Transform pivot,AudioClip clip,bool loop){
            var a=pivot.gameObject.AddComponent<AudioSource>();
            a.clip=clip;a.playOnAwake=false;a.loop=loop;a.volume=0;
            a.spatialBlend=.46f;a.spread=74;a.dopplerLevel=0;a.minDistance=1.35f;a.maxDistance=9;
            a.priority=110;
            return a;
        }
        static AudioClip Sound(bool lip){
            // Motor commutation, brush friction and a short damped rubber flip.
            const int rate=24000;
            int n=lip?3408:12000;
            var pcm=new float[n];
            var seed=new System.Random(lip?119:23);
            float low=0,band=0;
            for(int j=0;j<n;j++){
                float t=j/(float)rate,s=t*2*Mathf.PI;
                float noise=(float)(seed.NextDouble()*2-1);
                low+=(noise-low)*.075f;band+=(noise-band)*.43f;
                if(lip){
                    float click=.53f*Mathf.Exp(-t*96)*Mathf.Sin(s*127);
                    float flex=.36f*Mathf.Sin(s*(354-900*t))+.56f*band+.09f*noise;
                    pcm[j]=(click+flex*Mathf.Exp(-t*27))*Mathf.Clamp01(t*930);
                }else{
                    float whirr=.24f*Mathf.Sin(s*98+.22f*Mathf.Sin(10*s))+.09f*Mathf.Sin(s*294);
                    pcm[j]=whirr+(.66f*low+.21f*band)*Mathf.Min(1f,Mathf.Min(t,.5f-t)*86);
                }
            }
            var clip=AudioClip.Create(lip?"R171 lip":"R171 motor",n,1,rate,false);
            clip.SetData(pcm,0);return clip;
        }
        void Before(ScriptableRenderContext context,Camera cam){
            bool valid=Refracting&&cam&&cam.TryGetComponent<UniversalAdditionalCameraData>(out var data)&&data.requiresColorTexture;
            Shader.SetGlobalVector(Colour,new Vector4(valid?1:0,Blades,0,0));
        }
        void ReleaseCopy(){
            if(capture&&capture.requiresColorOption==CameraOverrideOption.On)capture.requiresColorOption=saved;
            capture=null;Refracting=false;
        }
        internal void Step(bool inside){
            if(!arms)return;
            bool copy=inside&&!view.XrActive&&R160Quality.Tier>0&&R170Glass.Water>.006f&&view.ActiveCamera;
            if(capture&&(!copy||capture.gameObject!=view.ActiveCamera.gameObject))ReleaseCopy();
            if(copy&&!capture){
                capture=view.ActiveCamera.GetUniversalAdditionalCameraData();
                saved=capture.requiresColorOption;
                capture.requiresColorOption=CameraOverrideOption.On;
            }
            Refracting=copy&&capture&&capture.requiresColorTexture;
            if(inside!=arms.enabled)arms.enabled=inside;
            float p=R170Glass.Phase;
            int turn=R170Glass.Sweeps*2+(p>=.5f?1:0);
            bool run=inside&&R170Glass.Moving&&Time.timeScale>0&&!AudioListener.pause&&!R148Drive.Starting;
            float rate=R170Glass.Fast?1:.79f;
            float level=inside&&!AudioListener.pause?(mix?mix.FXLevel:.6f):0;
            if(turn>turns&&moving&&level>0){
                Reversals++;
                lip.pitch=rate*((turn&1)!=0?1.12f:.92f);
                lip.volume=(.37f-.095f*R170Glass.Water)*level;lip.Play();
            }
            turns=turn;moving=run;
            fade=Mathf.MoveTowards(fade,run?1:0,Time.deltaTime*24);
            float torque=1-Mathf.Abs(Mathf.Repeat(p*4,2)-1);
            motor.pitch=rate*(.78f+torque*.34f);
            motor.volume=level*fade*(.093f+.072f*torque);
            if(motor.volume>.001f){if(!motor.isPlaying)motor.Play();}
            else if(motor.isPlaying)motor.Stop();
            if(!inside&&lip.isPlaying)lip.Stop();
        }
        internal void Dispose(){
            RenderPipelineManager.beginCameraRendering-=Before;
            ReleaseCopy();
            if(Current==this){Current=null;Shader.SetGlobalVector(Colour,Vector4.zero);}
            if(arms){arms.enabled=false;Object.Destroy(arms.gameObject);}
            if(finish)Object.Destroy(finish);
            if(mesh)Object.Destroy(mesh);
            if(drive)Object.Destroy(drive);
            if(rubber)Object.Destroy(rubber);
        }
        Mesh Hardware(int count,bool stout){
            // x is a fraction of reach. y and z are metric section offsets.
            var pts=new List<Vector3>(3500);
            var uv=new List<Vector2>(3500);
            var ix=new List<int>(6500);
            int arm=0;
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float value){
                int k=pts.Count;
                pts.Add(a);pts.Add(b);pts.Add(c);pts.Add(d);
                for(int j=0;j<4;j++)uv.Add(new Vector2(arm,value));
                ix.Add(k);ix.Add(k+1);ix.Add(k+2);ix.Add(k);ix.Add(k+2);ix.Add(k+3);
            }
            void Rail(Vector3 a,Vector3 b,float w0,float w1,float thickness,float tone){
                var up=new Vector3(0,0,thickness);
                var left=new Vector3(0,-w0,0);var right=new Vector3(0,-w1,0);
                Vector3 al=a+left,ar=a-left,bl=b+right,br=b-right;
                Quad(al,ar,br,bl,tone*.92f);
                Quad(al+up,bl+up,br+up,ar+up,tone);
                Quad(al,bl,bl+up,al+up,tone*1.6f);
                Quad(ar,ar+up,br+up,br,tone*.6f);
                Quad(al,al+up,ar+up,ar,tone*.72f);
                Quad(bl,br,br+up,bl+up,tone*.72f);
            }
            void Pin(float x,float radius,float z,float h,float tone){
                Vector3 a=new Vector3(x,0,z),up=new Vector3(0,0,h);
                Vector3 Rim(int k)=>a+new Vector3(radius*1.6f*Mathf.Cos(k*.523599f),radius*Mathf.Sin(k*.523599f),0);
                for(int i=0;i<12;i++){
                    var b=Rim(i);var c=Rim(i+1);
                    Quad(b,c,c+up,b+up,tone*(.95f+.4f*Mathf.Cos(i*.523599f)));
                    Quad(a,b,c,a,tone*.8f);
                    Quad(a+up,c+up,b+up,a+up,tone);
                }
            }
            for(;arm<count;arm++){
                float width=stout?.0074f:.0061f;
                Pin(0,.018f,.001f,.017f,.29f);Pin(0,.010f,.018f,.01f,.78f);
                for(int k=0;k<16;k++){
                    float x=.13f+.054f*k;
                    Rail(new Vector3(x,0,0),new Vector3(x+.054f,0,0),width*.75f,width*.75f,.004f,.073f);
                    Rail(new Vector3(x,0,.004f),new Vector3(x+.054f,0,.004f),width,width,.006f,.22f);
                }
                Vector3 Link(float s)=>new Vector3(.56f*s,.019f*Mathf.Sin(s*Mathf.PI),.018f+.013f*Mathf.Sin(s*Mathf.PI));
                for(int i=0;i<8;i++){
                    float u=i*.125f;
                    Rail(Link(u),Link(u+.125f),.0075f-u*.003f,.0075f-(u+.125f)*.003f,.006f,.39f);
                }
                for(int k=-1;k<=1;k+=2){
                    Rail(new Vector3(.56f,0,.018f),new Vector3(.56f+k*.218f,0,.011f),.005f,.003f,.004f,.34f);
                    Pin(.56f+k*.218f,.004f,.009f,.006f,.58f);
                }
                Rail(new Vector3(.528f,0,.009f),new Vector3(.592f,0,.009f),.009f,.009f,.009f,.32f);
                Pin(.56f,.007f,.018f,.009f,.74f);
            }
            var m=new Mesh{name="R171 graphite arms, hinge caps and spring bows"};
            m.SetVertices(pts);m.SetUVs(0,uv);m.SetTriangles(ix,0);
            Triangles=ix.Count/3;
            m.bounds=new Bounds(new Vector3(0,1,.5f),new Vector3(3,2.3f,3.5f));
            m.UploadMeshData(true);
            return m;
        }
    }
}
