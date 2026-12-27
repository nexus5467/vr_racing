// NEW R14.37. Separate the extra dial hardware from the live R11 backing.
// Stand and cockpit share the same surround. The stand also has a cold face.
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    internal sealed class R177Dial
    {
        static readonly int State=Shader.PropertyToID("_R177Instrument");
        Mesh geometry;
        GameObject child;
        Material finish;
        MeshRenderer display;
        PG.CarController driver;
        Rigidbody body;
        bool hall;
        int slot;
        bool positioned;
        // The game camera is centred over the steering wheel, the display
        // camera looks across the dash. Preserve the left edge at 16:9.
        static readonly Vector3 RoadOffset=new Vector3(-.019f,0,-.008f);
        static readonly Vector3 BoothOffset=new Vector3(-.035f,0,-.010f);
        public int Faces=>geometry?(int)geometry.GetIndexCount(0)/3:0;
        public bool Showing=>display&&display.enabled&&!display.forceRenderingOff&&display.gameObject.activeInHierarchy;
        public void Build(Transform owner,int id,bool showcase,Vector3 standShift){
            var shader=Resources.Load<Shader>("R177DialFinish");
            if(!shader||!shader.isSupported)return;
            var asset=Resources.Load<TextAsset>("R177Dial");
            if(!asset)return;
            slot=id;hall=showcase;
            try{
                using(var r=new BinaryReader(new MemoryStream(asset.bytes,false))){
                    if(r.ReadUInt32()!=0x37373152u)return;
                    r.BaseStream.Position=4+4*(slot-9);
                    int start=r.ReadInt32(),end=r.ReadInt32();
                    if(start<20||end>r.BaseStream.Length||end-start<16)return;
                    r.BaseStream.Position=start;
                    int total=r.ReadInt32(),indices=r.ReadInt32(),drive=r.ReadInt32(),road=r.ReadInt32();
                    if(total>65535||drive<3||drive>total||indices%3!=0||road%3!=0||
                        road<3||road>indices||end-start!=16+16*total+2*indices)return;
                    int count=hall?total:drive;
                    var p=new Vector3[count];var n=new Vector3[count];var tags=new Vector2[count];
                    for(int k=0;k<count;k++){
                        p[k]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        n[k]=new Vector3(r.ReadSByte(),r.ReadSByte(),r.ReadSByte()).normalized;
                        tags[k]=new Vector2(r.ReadByte(),slot);
                    }
                    r.BaseStream.Position=start+16+16*total;
                    var tri=new int[hall?indices:road];
                    for(int k=0;k<tri.Length;k++){
                        tri[k]=r.ReadUInt16();if(tri[k]>=count)return;
                    }
                    geometry=new Mesh{name="R177 instrument surround "+slot,vertices=p,normals=n,uv=tags,triangles=tri};
                    geometry.UploadMeshData(true);
                }
            }finally{Resources.UnloadAsset(asset);}
            child=new GameObject(geometry.name){layer=owner.gameObject.layer};
            child.transform.SetParent(owner,false);
            if(hall)child.transform.localPosition=standShift+(slot==10?BoothOffset:Vector3.zero);
            var filter=child.AddComponent<MeshFilter>();filter.sharedMesh=geometry;
            finish=new Material(shader){name=geometry.name};
            finish.SetFloat("_Stand",hall?1:0);
            display=child.AddComponent<MeshRenderer>();display.enabled=false;
            display.sharedMaterial=finish;
            display.shadowCastingMode=ShadowCastingMode.Off;display.receiveShadows=false;
            display.lightProbeUsage=LightProbeUsage.Off;display.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(!hall){
                driver=owner.GetComponent<PG.CarController>();
                if(slot==9)body=owner.GetComponent<Rigidbody>();
                if(owner.TryGetComponent<PG.VehicleDamageController>(out var damage))
                    damage.IgnoreDeformMeshes.Add(filter);
            }
        }
        public void Hide(){if(display)display.enabled=false;}
        public void Tick(){
            if(!display)return;
            // R11 creates its live panel after R176 has fitted the vehicle.
            // Move the whole rigid mount and our surround together, once.
            if(!hall&&slot==10&&!positioned&&driver){
                var original=driver.transform.Find("R11 S34Race interior/Detailed instrument panel");
                if(original){
                    original.localPosition=RoadOffset;
                    child.transform.localPosition=RoadOffset;
                    positioned=true;
                    Debug.Log("R177 S34 connected screen and key tray");
                }
            }
            bool visible=hall?R174Detail.ExhibitLevel(slot)==0:
                driver&&R174Detail.PlayerSlot==slot&&R174Detail.PlayerCabin;
            if(display.enabled!=visible)display.enabled=visible;
            if(!visible||hall)return;
            float level=R148Instruments.Level;
            float bank=R179Readout.Bank(driver);
            if(!R148Instruments.Testing){
                if(slot==9&&body){
                    float slip=R179Readout.Slip(driver.transform.InverseTransformDirection(body.velocity));
                    bank=Mathf.InverseLerp(3,40,Mathf.Abs(slip));
                }
                if(slot==11)bank=Mathf.InverseLerp(0,30,Vector3.Angle(driver.transform.up,Vector3.up));
            }
            finish.SetVector(State,new Vector4(level,bank,R174Detail.DriveXR?.68f:1,0));
        }
        public void Release(){
            if(child)Object.Destroy(child);
            if(finish)Object.Destroy(finish);
            if(geometry)Object.Destroy(geometry);
        }
    }
}
