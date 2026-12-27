// NEW R14.36. One near-only accessory batch per measured late-catalogue car.
// Positions are in stand coordinates. Never parent to a moving light or a wheel.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1964),DisallowMultipleComponent]
    public sealed class R176Coach : MonoBehaviour
    {
        static readonly Vector3[] Stand={
            new Vector3(0,.09517111f,-.0035583973f),
            new Vector3(0,.13718177f,.018342495f),
            new Vector3(0,.20800008f,.010267496f)
        };
        static readonly string[] Locator={"PG86_Bumper_F_Light_2_3_R_","G34_Body_Glass_Headlight_F_R_","GMS_4x4_Body_MainLight_FR"};
        static readonly Vector3[] Measured={
            new Vector3(.6200f,.5936f,2.0171f),
            new Vector3(.58498654f,.77029654f,2.02678853f),
            new Vector3(.51645f,.9564f,2.14485f)
        };
        public int Slot{get;private set;}
        public int Faces{get;private set;}
        public float AnchorError{get;private set;}
        public bool Showing=>draw&&draw.enabled&&!draw.forceRenderingOff&&draw.gameObject.activeInHierarchy;
        internal readonly R177Fair Fair=new R177Fair();
        readonly R177Dial dial=new R177Dial();
        public int CabinFaces=>dial.Faces;
        public bool CabinShowing=>dial.Showing;
        public int PanelCount=>Fair.Count;
        public int Moved=>Fair.Moved;
        public int NormalCount=>Fair.NormalCount;
        internal void Describe(){
            Debug.Log($"R177 COACH slot={Slot} gallery={gallery} panels={PanelCount} moved={Moved} normals={NormalCount} cabin={CabinFaces}");
        }
        bool gallery;
        MeshRenderer draw;
        Mesh mesh;
        Material surface;

        public static R176Coach Install(Transform owner,int slot,List<Renderer> exterior){
            if(!owner||slot<9||slot>11)return null;
            if(owner.TryGetComponent<R176Coach>(out var previous))return previous;
            bool stand=exterior==null;
            int index=slot-9;
            Vector3 correction=stand?Vector3.zero:Stand[index];
            // Independent spatial gate. Refuse a changed donor before creating
            // a mesh. It is safer to retain its stock trim on that revision.
            float error=float.PositiveInfinity;
            foreach(var f in owner.GetComponentsInChildren<MeshFilter>(true)){
                if(f.name!=Locator[index]||!f.sharedMesh)continue;
                var centre=owner.InverseTransformPoint(f.transform.TransformPoint(f.sharedMesh.bounds.center));
                error=(centre+correction-Measured[index]).magnitude;
                break;
            }
            if(error>.038f){
                Debug.LogWarning($"R176 Coach anchor mismatch slot={slot} gallery={stand} offset={error:F5}");
                return null;
            }
            var shader=Resources.Load<Shader>("R176CoachTrim");
            if(!shader||!shader.isSupported)return null;
            var asset=Resources.Load<TextAsset>("R176CoachData");
            if(!asset)return null;
            Mesh part=null;
            try{
                using(var file=new BinaryReader(new MemoryStream(asset.bytes,false))){
                    if(file.ReadUInt32()!=0x36373152u)return null;
                    file.BaseStream.Position=4+4*index;
                    int start=file.ReadInt32(),end=file.ReadInt32();
                    if(start<20||end>file.BaseStream.Length||end-start<16)return null;
                    file.BaseStream.Position=start;
                    int all=file.ReadInt32(),indices=file.ReadInt32();
                    int road=file.ReadInt32(),driving=file.ReadInt32();
                    if(all>65535||indices%3!=0||driving%3!=0||road<3||driving<3||road>all||
                       driving>indices||end-start!=16+16*all+2*indices)return null;
                    int n=stand?all:road;
                    var xyz=new Vector3[n];var normals=new Vector3[n];var tags=new Vector2[n];
                    for(int k=0;k<n;k++){
                        xyz[k]=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle())-correction;
                        normals[k]=new Vector3(file.ReadSByte(),file.ReadSByte(),file.ReadSByte()).normalized;
                        tags[k]=new Vector2(file.ReadByte(),slot);
                    }
                    file.BaseStream.Position=start+16+all*16;
                    var triangles=new int[stand?indices:driving];
                    for(int k=0;k<triangles.Length;k++){
                        triangles[k]=file.ReadUInt16();if(triangles[k]>=n)return null;
                    }
                    part=new Mesh{name="R176 Coach "+slot,vertices=xyz,normals=normals,uv=tags,triangles=triangles};
                    part.UploadMeshData(true);
                }
            }finally{Resources.UnloadAsset(asset);}
            var result=owner.gameObject.AddComponent<R176Coach>();
            result.Slot=slot;result.gallery=stand;result.AnchorError=error;
            result.mesh=part;result.Faces=(int)part.GetIndexCount(0)/3;
            result.surface=new Material(shader){name="R176 trim "+slot};
            result.surface.SetFloat("_Stand",stand?1:0);
            var node=new GameObject(part.name){layer=owner.gameObject.layer};
            node.transform.SetParent(owner,false);
            var filter=node.AddComponent<MeshFilter>();filter.sharedMesh=part;
            var r=result.draw=node.AddComponent<MeshRenderer>();
            r.enabled=false;r.sharedMaterial=result.surface;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            exterior?.Add(r);
            if(!stand&&owner.TryGetComponent<PG.VehicleDamageController>(out var damage))
                damage.IgnoreDeformMeshes.Add(filter);
            Debug.Log($"R176 Coach slot={slot} gallery={stand} faces={result.Faces} anchorMM={error*1000:F3}");
            result.dial.Build(owner,slot,stand,Stand[index]);
            if(!stand){result.Fair.Driver(owner);result.Describe();}
            return result;
        }
        void LateUpdate(){
            dial.Tick();
            if(!draw)return;
            bool show=gallery?R174Detail.ExhibitLevel(Slot)==0:
                R174Detail.PlayerSlot==Slot&&!R174Detail.PlayerCabin&&!R174Detail.DriveXR&&
                R174Detail.PlayerLevel>=0&&R174Detail.PlayerLevel<2&&R160Quality.Tier>0;
            if(draw.enabled!=show)draw.enabled=show;
        }
        void OnDisable(){dial.Hide();if(draw)draw.enabled=false;}
        void OnDestroy(){dial.Release();Fair.Release();if(mesh)Destroy(mesh);if(surface)Destroy(surface);if(draw)Destroy(draw.gameObject);}
    }
}
