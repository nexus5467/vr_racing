using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // The catalogue's Chassis child includes a floor and centering correction.
    // R152 geometry was baked in the parent stand, not in the car's frame.
    [DefaultExecutionOrder(1955)]
    public sealed class R153Lamps : MonoBehaviour
    {
        static readonly Vector3[] StandOffsets = {
            new Vector3(-.006969452f,.05169989f,.016266823f),
            new Vector3(0,.015f,.07478285f),
            new Vector3(0,.015f,.06061101f),
            new Vector3(0,.015f,-.016119957f),
            new Vector3(0,.015f,-.0041413307f),
            new Vector3(0,.015f,-.0563612f),
            new Vector3(0,.015f,.033373833f),
            new Vector3(0,.015f,.014626026f),
            new Vector3(0,.015f,.033373833f),
            new Vector3(0,.09517111f,-.0035583973f),
            new Vector3(0,.13718177f,.018342495f),
            new Vector3(0,.20800008f,.010267496f)
        };
        static readonly int[] FirstProjector = {-1,3,6,3,4,4,5,3,3};
        static readonly int Road = Shader.PropertyToID("_RoadSet");
        static readonly int State = Shader.PropertyToID("_RoadSignals");
        static readonly int Back = Shader.PropertyToID("_RoadReverse");
        static readonly int Journey = Shader.PropertyToID("_R146Journey");
        static readonly int EnvironmentId = Shader.PropertyToID("_R09Environment");
        public int Model { get; private set; }
        public MeshRenderer Front { get; private set; }
        public MeshRenderer Tail { get; private set; }
        public Vector4 Signals { get; private set; }
        public bool Reverse { get; private set; }

        R159RoadLight road;
        PG.CarController car;
        PG.LightObject[] switches;
        Material front,tail,cover,liner,ruby;
        Mesh headMesh,tailMesh;
        bool settled;
        int installedFrame;

        public static void Install(PG.CarController car,int index,List<Renderer> exterior,Material hardware)
        {
            if(hardware) hardware.SetFloat(Road,0);
            if(!car || index<0 || index>=StandOffsets.Length)return;
            var kit=car.GetComponent<R153Lamps>();
            if(!kit){
                var f=Resources.Load<Shader>("R152Front");
                var t=Resources.Load<Shader>("R152Tail");
                var b=Resources.Load<Shader>("R153LampBacking");
                var c=Resources.Load<Shader>("R11Lens");
                if(!f||!t||!b||!c||!f.isSupported||!t.isSupported||!b.isSupported||!c.isSupported){
                    Debug.LogWarning("R153 lamp shaders unavailable, keeping factory lamps");
                    return;
                }
                kit=car.gameObject.AddComponent<R153Lamps>();
                kit.car=car;
                kit.Model=index;
                kit.installedFrame=Time.frameCount;
                try{
                    kit.headMesh=Load(index,false);
                    kit.tailMesh=Load(index,true);
                }catch(System.Exception e){
                    Debug.LogWarning("R153 lamp geometry unavailable, keeping factory lamps: "+e.Message);
                    kit.enabled=false;
                    Destroy(kit);
                    return;
                }
                kit.front=new Material(f){name="R153 projectors"};
                kit.tail=new Material(t){name="R153 brake diodes"};
                kit.front.SetFloat(Road,1);
                kit.tail.SetFloat(Road,1);
                kit.cover=new Material(c){name="R153 clear front lens"};
                // R11Lens selects its clear front coating when local z > 1.
                var frontOnly=Matrix4x4.zero;
                frontOnly.m23=2;
                kit.cover.SetMatrix("_BodyLocal",frontOnly);
                kit.liner=new Material(b){name="R153 graphite reflector"};
                kit.ruby=new Material(b){name="R153 unlit tail substrate"};
                kit.ruby.SetFloat("_Ruby",1);
                kit.switches=car.GetComponentsInChildren<PG.LightObject>();
                kit.FitBacking();
                kit.Front=kit.Part(kit.headMesh,kit.front);
                kit.Tail=kit.Part(kit.tailMesh,kit.tail);
                kit.road=car.gameObject.AddComponent<R159RoadLight>();
                if(index==0&&!car.GetComponent<R172Optics>())car.gameObject.AddComponent<R172Optics>();
            }
            if(!kit.enabled)return;
            kit.road.Select(kit);
            kit.Sync(true);
            if(hardware&&index==0) hardware.SetFloat(Road,1);
            if(!exterior.Contains(kit.Front))exterior.Add(kit.Front);
            if(!exterior.Contains(kit.Tail))exterior.Add(kit.Tail);
        }

        // Only expand the selected car. Skip the other records without constructing
        // their Unity meshes or allocating their vertex/index buffers.
        static Mesh Load(int index,bool rear)
        {
            var src=Resources.Load<TextAsset>(rear?"R152TailFit":"R152FrontOptics");
            if(!src)throw new FileNotFoundException("R152 optics");
            var bytes=src.bytes;
            Resources.UnloadAsset(src);
            using(var file=new MemoryStream(bytes,false))
            using(var reader=new BinaryReader(rear?(Stream)file:new DeflateStream(file,CompressionMode.Decompress))){
                if(!rear&&reader.ReadInt32()!=StandOffsets.Length)throw new InvalidDataException("Front catalogue size");
                byte[] skip=rear?null:new byte[8192];
                int n=0,m=0;
                for(int k=0;k<=index;k++){
                    n=reader.ReadInt32();m=reader.ReadInt32();
                    if(n<3||n>65535||m<3||m>300000||m%3!=0)throw new InvalidDataException("Optics "+k);
                    if(k==index)break;
                    if(rear)file.Seek(n*20+m*2,SeekOrigin.Current);
                    else for(int left=n*9+m*2;left>0;){
                        int size=reader.Read(skip,0,Mathf.Min(left,skip.Length));
                        if(size==0)throw new EndOfStreamException();
                        left-=size;
                    }
                }
                var p=new Vector3[n];
                var uv=new Vector4[n];
                var triangles=new int[m];
                for(int j=0;j<n;j++){
                    if(rear){
                        p[j]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                        uv[j]=new Vector4(reader.ReadSingle(),reader.ReadSingle(),index,0);
                    }else{
                        p[j]=new Vector3(reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16())*.0001f;
                        uv[j]=new Vector4(reader.ReadSByte()/127f,reader.ReadSByte()/127f,reader.ReadByte(),index);
                    }
                    p[j]-=StandOffsets[index];
                }
                for(int j=0;j<m;j++){
                    triangles[j]=reader.ReadUInt16();
                    if(triangles[j]>=n)throw new InvalidDataException("Optics index");
                }
                var mesh=new Mesh{name=(rear?"R153 Tail ":"R153 Front ")+index,vertices=p};
                mesh.SetUVs(0,uv);
                mesh.triangles=triangles;
                mesh.RecalculateNormals();
                mesh.UploadMeshData(rear||index!=R154Rally.Slot);
                return mesh;
            }
        }

        MeshRenderer Part(Mesh mesh,Material material)
        {
            var go=new GameObject(mesh.name);
            go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return r;
        }

        void FitBacking()
        {
            foreach(var r in GetComponentsInChildren<MeshRenderer>()){
                if(!r.enabled)continue;
                string part=r.name;
                if(Model>=9){
                    // Keep native pop-ups, front turn signals, and S34 bumper reverse lights.
                    // PG soft switching may write _EmissionColor, ignored by these backings.
                    if(part.StartsWith("PG86_Bumper_F_Light_")||part.StartsWith("GMS_4x4_Body_MainLight_F")||
                       part.StartsWith("G34_Body_Glass_Headlight"))r.sharedMaterial=cover;
                    else if(part.StartsWith("G34_Body_Light_Main1_F"))r.sharedMaterial=liner;
                    else if(part.StartsWith("G34_Body_Light_Brake_")||part.StartsWith("G34_Body_Light_R_")||
                            part.StartsWith("GMS_4x4_Body_BrakeLight_")||part.StartsWith("GMS_4x4_Body_MainLight_R")||
                            part.StartsWith("PG86_Body_Light_Stop_")||part.StartsWith("PG86_Body_Light_B_"))r.sharedMaterial=ruby;
                    else if(part.StartsWith("G34_Body_Light_Turn_R")||part.StartsWith("GMS_4x4_Body_Turn_R")||
                            part.StartsWith("GMS_4x4_Body_ReverseLight_")||part.StartsWith("PG86_Body_Light_Reverse_")||
                            part.StartsWith("PG86_Body_Light_Turn_B"))r.sharedMaterial=liner;
                    continue;
                }
                if(Model==0?(part!="body_car"&&part!="logo_car"):part!="Body")continue;
                var mats=r.sharedMaterials;
                bool changed=false;
                for(int j=0;j<mats.Length;j++){
                    if(!mats[j])continue;
                    string id=mats[j].name;
                    if(id=="Tail"||id=="M_Light"||id=="R09_BrakeLens")mats[j]=Model==0?liner:ruby;
                    else if(id=="Projector")mats[j]=j==FirstProjector[Model]?cover:liner;
                    else continue;
                    changed=true;
                }
                if(changed)r.sharedMaterials=mats;
            }
        }

        void LateUpdate()
        {
            // Vehicle switching can occur in Update, before the new PG soft-switch
            // components initialize in Start. Refit once after that initialization.
            if(!settled&&Time.frameCount>installedFrame){
                if(Model>=9)FitBacking();
                settled=true;
            }
            Sync(false);
        }

        void Sync(bool force)
        {
            var region=Shader.GetGlobalVector(EnvironmentId);
            float night=Mathf.Clamp01(Mathf.Max(Shader.GetGlobalVector(Journey).x,Mathf.Max(region.x,region.y)));
            bool reverse=car.CurrentGear<0;
            // CurrentBrake is held at zero while the starter turns. Keep the
            // pedal circuit live then too. In reverse the same pedal can mean
            // acceleration, so use UVCP's resolved brake in that gear.
            float brake=car.CurrentBrake;
            if(!reverse&&car.CarControl!=null)brake=Mathf.Max(brake,car.CarControl.BrakeReverse);
            var state=new Vector4(night,Mathf.Clamp01(brake),0,0);
            foreach(var lamp in switches){
                if(!lamp||!lamp.LightIsOn)continue;
                switch(lamp.CarLightType){
                    case PG.CarLightType.Main: state.x=1;break;
                    case PG.CarLightType.Brake: state.y=1;break;
                    case PG.CarLightType.Reverse: reverse=true;break;
                    case PG.CarLightType.TurnLeft: state.z=1;break;
                    case PG.CarLightType.TurnRight: state.w=1;break;
                    case PG.CarLightType.Alarm: state.z=state.w=1;break;
                }
            }
            if(!force&&road&&road.isActiveAndEnabled)state.x=road.Step(state.x,state.y,reverse);
            if(force||state!=Signals){
                Signals=state;
                front.SetVector(State,state);
                tail.SetVector(State,state);
            }
            if(force||reverse!=Reverse){
                Reverse=reverse;
                tail.SetFloat(Back,reverse?1:0);
            }
        }

        void OnDestroy()
        {
            if(Front)Destroy(Front.gameObject);
            if(Tail)Destroy(Tail.gameObject);
            foreach(var o in new Object[]{headMesh,tailMesh,front,tail,cover,liner,ruby})if(o)Destroy(o);
        }
    }
}
