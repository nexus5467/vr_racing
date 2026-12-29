using System.IO;
using UnityEngine;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // One local irradiance estimate per car, shared between eyes. No render
    // targets or extra lights. The route samples are baked from static geometry.
    [DefaultExecutionOrder(1952), DisallowMultipleComponent]
    public sealed class R144CabinLight : MonoBehaviour
    {
        struct Station {
            public Vector3 point, right;
            public Vector4 left, centre, outer;
            public Vector4 Read(Vector3 p) {
                float w=Vector3.Dot(p-point,right)/6;
                return Vector4.Lerp(centre,w<0?left:outer,Mathf.Abs(w));
            }
        }
        // NEW R14.38. All vehicle surfaces use one filtered route light in
        // world axes. Never reuse player-local normals for an opposing car.
        static readonly int RouteKey=Shader.PropertyToID("_R178Key");
        static readonly int Sky=Shader.PropertyToID("_R144Sky");
        static readonly int Bounce=Shader.PropertyToID("_R144Bounce");
        static readonly int Beam=Shader.PropertyToID("_R144Beam");
        static readonly int Source=Shader.PropertyToID("_R144Source");
        static readonly int Edges=Shader.PropertyToID("_R144Edges");
        static readonly int Water=Shader.PropertyToID("_R144Water");
        static readonly int Journey=Shader.PropertyToID("_R146Journey");
        static readonly int Rain=Shader.PropertyToID("_R11Wet");
        static readonly Vector4 Clear=new Vector4(1,1,1,0);
        static readonly Vector3 Moon=new Vector3(-.461464f,.536805f,.706322f);
        Station[] route;
        Vector3 sun;
        R08Passage port;
        R11Companion ocean;
        static readonly int Wake=Shader.PropertyToID("_R145Wake");
        static readonly int Plume=Shader.PropertyToID("_R190Plume");
        static readonly int Scatter=Shader.PropertyToID("_R145Scatter");
        Transform car;
        XrViewDirector view;
        int nearest=-1;
        bool open,reset;
        Vector3 last;
        Vector4 sky,source,bounce,edges;
        Vector3 key;
        float depth;
        static Vector3 Position(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        static Vector4 Read(BinaryReader b)=>new Vector4(b.ReadByte(),b.ReadByte(),b.ReadByte(),b.ReadByte())*(1f/255f);
        void Awake(){
            port=FindObjectOfType<R08Passage>();
            ocean=GetComponent<R11Companion>();
            var asset=Resources.Load<TextAsset>("R144Light");
            if(!asset){Debug.LogError("R144 missing daylight");enabled=false;return;}
            using(var b=new BinaryReader(new MemoryStream(asset.bytes,false))){
                int header=b.ReadInt32(),count=b.ReadInt32();
                if(header!=0x31594144||count<2||count>50000||b.BaseStream.Length!=20L+36L*count)
                    throw new InvalidDataException("R144 invalid daylight");
                sun=Position(b);
                route=new Station[count];
                for(int j=0;j<count;j++)route[j]=new Station{point=Position(b),right=Position(b),left=Read(b),centre=Read(b),outer=Read(b)};
            }
            Resources.UnloadAsset(asset);
            Debug.Log("R144 daylight ready "+route.Length);
        }
        public void Attach(Transform body,XrViewDirector director,int id){
            car=body;view=director;open=id==0;reset=true;nearest=-1;
        }
        Vector4 Sample(Vector3 p){
            // Normal driving searches 13 candidates. Only spawns and teleports
            // need a full lookup. Use world distance on the stacked spiral.
            float best=float.MaxValue;
            int chosen=-1;
            for(int pass=0;pass<2;pass++){
                bool local=pass==0&&nearest>=0;
                int start=local?Mathf.Max(0,nearest-6):0;
                int end=local?Mathf.Min(route.Length,nearest+7):route.Length;
                for(int j=start;j<end;j++){
                    float d=(route[j].point-p).sqrMagnitude;
                    if(d<best){best=d;chosen=j;}
                }
                if(!local||best<25*25)break;
            }
            nearest=chosen;
            if(best>44*44)return Clear;
            var a=route[chosen];
            var value=a.Read(p);
            int left=Mathf.Max(chosen-1,0),right=Mathf.Min(chosen+1,route.Length-1);
            int other=(route[left].point-p).sqrMagnitude<(route[right].point-p).sqrMagnitude?left:right;
            var b=route[other];
            var delta=b.point-a.point;
            float len=delta.sqrMagnitude;
            if(len>.04f && len<169)value=Vector4.Lerp(value,b.Read(p),Vector3.Dot(p-a.point,delta)/len);
            return value;
        }
        static float Ramp(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void LateUpdate(){
            if(!car||!view||!view.ActiveCamera||route==null)return;
            var pos=car.position;
            bool jump=reset||(pos-last).sqrMagnitude>64*64;
            if(jump)nearest=-1;
            last=pos;reset=false;
            bool finale=port&&port.Inside;
            // Cross-fade over metres, independent of vehicle speed. The portal has
            // an immediate change in direction, but retains a short blue afterglow.
            bool sea=!finale&&pos.x< -4190;
            float dusk=Ramp(1330,1580,-pos.x);
            float dive=Ramp(4190,4550,-pos.x);
            float emerge=finale?Ramp(8650,9020,-pos.x):0;
            float quayBlend=finale?Ramp(11200,11880,-pos.x):0;
            Shader.SetGlobalVector(Journey,new Vector4(dusk,dive,emerge,quayBlend));
            float blend=jump?1:1-Mathf.Exp(-Mathf.Min(.1f,Time.unscaledDeltaTime)*8.8f);
            var sample=dusk>=1?Clear:Vector4.Lerp(Sample(pos),Clear,dusk);
            float roof=sample.w*(1-Ramp(.4f,.93f,(sample.y+sample.z)*.5f));
            float wet=Shader.GetGlobalVector(Rain).x;
            float visible=(sample.y+sample.z)*.5f;
            float sunlit=sample.x*(1-wet*.82f);
            var direction=sun;
            var fill=Vector3.Lerp(new Vector3(.51f,.61f,.79f),new Vector3(.89f,.96f,1.03f),visible);
            fill=Vector3.Lerp(fill,new Vector3(.47f,.58f,.73f),wet);
            fill=Vector3.Lerp(fill,new Vector3(.125f,.178f,.255f),roof);
            var local=new Vector3(.009f,.008f,.006f)*(1-roof);
            var direct=new Vector3(.89f,.764f,.584f)*sunlit;
            float left=sample.y,right=sample.z,dark=0,caustic=0;
            if(finale){
                var localPos=port.transform.InverseTransformPoint(pos);
                direction=port.transform.TransformDirection(Moon);
                float harbour=Ramp(2970,3630,localPos.z);
                float quay=Ramp(3360,3740,localPos.z);
                float lamps=.5f+.5f*Mathf.Cos(localPos.z*.09817f);
                left=harbour*(.66f+.34f*lamps);right=harbour*(.93f-.23f*lamps);
                local=new Vector3(.012f,.029f,.054f)*(1-quay)+new Vector3(.125f,.051f,.012f)*harbour*(.56f+.44f*lamps);
                fill=Vector3.Lerp(new Vector3(.105f,.252f,.357f),new Vector3(.23f,.35f,.544f),emerge);
                fill=Vector3.Lerp(fill,new Vector3(.484f,.363f,.329f),quay);
                direct=new Vector3(.19f,.305f,.52f)*(1-.51f*quay);
                dark=1;visible=.42f-.18f*harbour;
            }else{
                local+=new Vector3(.028f,.019f,.011f)*roof;
                dark=roof*.91f;
                if(dusk>0){
                    float line=.5f+.5f*Mathf.Sin(.076f*pos.x);
                    fill=Vector3.Lerp(fill,new Vector3(.465f,.37f,.617f),dusk);
                    var lamps=Vector3.Lerp(new Vector3(.022f,.032f,.085f),new Vector3(.109f,.023f,.058f),line);
                    local=Vector3.Lerp(local,lamps,dusk);
                    direct=Vector3.Lerp(direct,new Vector3(.23f,.15f,.29f),dusk);
                    left=Mathf.Lerp(left,.54f+.46f*line,dusk);
                    right=Mathf.Lerp(right,1-.46f*line,dusk);
                    dark=Mathf.Lerp(dark,.76f,dusk);
                    visible=Mathf.Lerp(visible,.38f,dusk);
                }
                if(sea){
                    float deep=Ramp(2,102,-pos.y);
                    // NEW R14.45. Share one filtered underwater key across
                    // paint, windows, rivals and dashboard, independent of head pose.
                    var waterFill=Vector3.Lerp(new Vector3(.235f,.51f,.70f),new Vector3(.069f,.243f,.401f),deep);
                    var fog=RenderSettings.fogColor;
                    float fogWeight=RenderSettings.fog?deep*.16f:0;
                    var veil=new Vector3(Mathf.Min(fog.r,.082f),Mathf.Min(fog.g,.215f),Mathf.Min(fog.b,.39f));
                    waterFill=Vector3.Lerp(waterFill,veil+new Vector3(.025f,.081f,.115f),fogWeight);
                    fill=Vector3.Lerp(fill,waterFill,dive);
                    local=Vector3.Lerp(local,new Vector3(.003f,.046f,.062f)*(1-.39f*deep),dive);
                    direction=Vector3.Lerp(direction,new Vector3(-.34f,.91f,.23f),dive);
                    direct=Vector3.Lerp(direct,new Vector3(.025f,.145f,.209f)*(1-.62f*deep),dive);
                    dark=Mathf.Lerp(dark,1,dive);
                    visible=Mathf.Lerp(visible,.27f-.2f*deep,dive);
                    caustic=dive*(.76f-.39f*deep);
                    left=Mathf.Lerp(left,.56f,dive);right=Mathf.Lerp(right,.56f,dive);
                }
            }
            var shadow=Vector4.zero;
            var glow=Vector3.zero;
            var plume=Vector4.zero;
            if(sea && ocean && ocean.InWater){
                shadow=ocean.Wake;glow=ocean.Scatter;
                float shade=shadow.w;
                // R14.50. Integrate water depth and the angle of incidence
                // through the roof. Retain lateral illumination under the body.
                float dense=Ramp(9,101,-pos.y);
                float top=Mathf.Clamp01(shadow.y);
                float attenuation=.94f-.29f*dense+.09f*top;
                glow=Vector3.Scale(glow,new Vector3(attenuation*(1-.39f*dense),
                                                   attenuation,attenuation+.09f*dense));
                if(R160Quality.Tier>0 && glow.sqrMagnitude>.000001f){
                    var world=car.TransformDirection(new Vector3(shadow.x,shadow.y,shadow.z));
                    plume=new Vector4(world.x,world.y,world.z,Mathf.Clamp01((glow.y+glow.z)*4f));
                }
                // The broad penumbra suppresses both light from above and water
                // caustics. The moving side light is added after this attenuation.
                fill*=1-.53f*shade;
                direct*=1-.83f*shade;
                visible*=1-.71f*shade;
                caustic*=1-.88f*shade;
                // The occluding body suppresses the sun. The lateral blue
                // spill still reaches the shadowed flank and the nearer window.
                float strength=Mathf.Clamp01((glow.y+glow.z)*3.4f);
                float side=Mathf.Clamp(shadow.x,-1,1)*strength;
                left=Mathf.Clamp01(left-.20f*side);
                right=Mathf.Clamp01(right+.20f*side);
                fill+=glow*(.096f+.048f*shade+.028f*top);
                local=local*(1-.7f*shade)+glow*(open?.18f:.134f);
            }
            float night=R171Event.City;
            if(night>0){
                fill=Vector3.Lerp(fill,new Vector3(.066f,.111f,.19f),night);
                direct*=1-.88f*night;
                local+=R171Night.Cabin*1.9f;
                dark=Mathf.Max(dark,night*.88f);
                visible*=1-night*.62f;
            }
            R159RoadLight.ApplyCabin(car,roof,ref fill,ref local);
            // Retain colour in the shade. The cool skylight and warmer road
            // return arrive through separate apertures and share one exposure.
            float openAir=(1-roof)*(1-dusk)*(1-night);
            float shadowFill=openAir*(1-sunlit);
            fill+=new Vector3(.012f,.028f,.037f)*shadowFill;
            local+=new Vector3(.041f,.032f,.022f)*(openAir*(.42f+.58f*sunlit)*(1-wet*.51f));
            if(!finale){
                local+=new Vector3(.032f,.017f,.008f)*(roof*(1-dusk));
                fill+=new Vector3(.009f,.012f,.024f)*(night*(1-roof));
            }
            // Smoother dark adaptation. Hard scene warps still reset immediately.
            // Adapt gradually across daylight, tunnel shade, the water and the
            // lunar harbour. Preserve abrupt spatial resets at actual portals.
            if(!jump){
                float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.12f,.12f,dark-source.w));
                float rate=Mathf.Lerp(7.9f,5.9f,approach);
                blend=1-Mathf.Exp(-Mathf.Min(.1f,Time.unscaledDeltaTime)*rate);
            }
            if(finale){
                float silver=1f-Mathf.Clamp01(quayBlend);
                fill+=new Vector3(.018f,.012f,.006f)*silver;
                local+=new Vector3(.038f,.019f,.007f)*quayBlend;
            }
            Shader.SetGlobalVector(Plume,plume);
            Shader.SetGlobalVector(Wake,shadow);
            Shader.SetGlobalVector(Scatter,new Vector4(glow.x,glow.y,glow.z,0));
            sky=Vector4.Lerp(sky,new Vector4(fill.x,fill.y,fill.z,roof),blend);
            source=Vector4.Lerp(source,new Vector4(direct.x,direct.y,direct.z,dark),blend);
            bounce=Vector4.Lerp(bounce,new Vector4(local.x,local.y,local.z,visible),blend);
            edges=Vector4.Lerp(edges,new Vector4(left,right,open?1:0,1),blend);
            key=Vector3.Lerp(key,direction,blend);
            depth=Mathf.Lerp(depth,caustic,blend);
            var unitKey=key.normalized;
            var beam=car.InverseTransformDirection(unitKey);
            Shader.SetGlobalVector(RouteKey,new Vector4(unitKey.x,unitKey.y,unitKey.z,1));
            var phase=pos.x*.103f+pos.z*.137f+Time.time*.58f;
            bool lean=R160Quality.Tier==0;
            Shader.SetGlobalVector(Sky,sky);Shader.SetGlobalVector(Source,source);
            Shader.SetGlobalVector(Bounce,bounce);Shader.SetGlobalVector(Edges,edges);
            Shader.SetGlobalVector(Beam,new Vector4(beam.x,beam.y,beam.z,lean?0:1));
            Shader.SetGlobalVector(Water,new Vector4(phase,Time.time*.36f-pos.x*.092f,depth,0));
        }
        void OnDisable(){
            Shader.SetGlobalVector(RouteKey,Vector4.zero);Shader.SetGlobalVector(Journey,Vector4.zero);
            Shader.SetGlobalVector(Plume,Vector4.zero);
            Shader.SetGlobalVector(Wake,Vector4.zero);Shader.SetGlobalVector(Scatter,Vector4.zero);
            Shader.SetGlobalVector(Sky,Clear);Shader.SetGlobalVector(Bounce,new Vector4(0,0,0,1));
            Shader.SetGlobalVector(Source,Vector4.zero);Shader.SetGlobalVector(Beam,Vector4.zero);
            Shader.SetGlobalVector(Edges,Vector4.zero);Shader.SetGlobalVector(Water,Vector4.zero);
        }
    }
}
