// NEW R14.37. Two 812 rear render meshes, with the same light state,
// damage and per-renderer properties as the low-cost versions.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.XR;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(2210),DisallowMultipleComponent]
    public sealed class R177Rear : MonoBehaviour
    {
        MeshFilter lamp,outlet;
        Mesh lampBase,outletBase,lampFine,outletFine;
        XrViewDirector director;
        Transform root;
        bool race,ready,failed,high;

        internal static void Install(GameObject owner,Transform chassis,bool driving)
        {
            if(owner.TryGetComponent<R177Rear>(out _))return;
            MeshFilter tail=null;
            if(driving){
                if(chassis.TryGetComponent<R153Lamps>(out var kit)&&kit.Tail)
                    tail=kit.Tail.GetComponent<MeshFilter>();
            }else{
                var part=chassis.Find("Rear lens carriers 0");
                if(part)tail=part.GetComponent<MeshFilter>();
            }
            var aero=owner.GetComponent<MeshFilter>();
            if(!tail||!aero||!tail.sharedMesh||!aero.sharedMesh){
                Debug.LogWarning("R177 rear retaining base assemblies");return;
            }
            var instance=owner.AddComponent<R177Rear>();
            instance.root=chassis;instance.race=driving;
            instance.lamp=tail;instance.outlet=aero;
            instance.lampBase=tail.sharedMesh;instance.outletBase=aero.sharedMesh;
            if(driving)instance.director=FindObjectOfType<XrViewDirector>();
        }

        static Mesh ReadLamp(BinaryReader b,bool driving)
        {
            int n=b.ReadInt32(),m=b.ReadInt32();
            if(n!=18212||m!=86400||b.BaseStream.Length!=8+20*n+2*m)
                throw new InvalidDataException("Unexpected R177 ruby layout");
            var p=new Vector3[n];var uv=new Vector3[n];
            var offset=driving?new Vector3(-.006969452f,.05169989f,.016266823f):Vector3.zero;
            for(int i=0;i<n;i++){
                p[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle())-offset;
                uv[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),0);
            }
            var t=new int[m];
            for(int i=0;i<m;i++){
                t[i]=b.ReadUInt16();if(t[i]>=n)throw new InvalidDataException("Optic index");
            }
            var mesh=new Mesh{name="812 formed rear light guides",vertices=p};
            mesh.SetUVs(0,uv);mesh.triangles=t;
            mesh.RecalculateNormals();mesh.UploadMeshData(true);
            return mesh;
        }

        void Prepare()
        {
            var tail=Resources.Load<TextAsset>("R177Ruby");
            var pipes=Resources.Load<TextAsset>("R177Outlet");
            try{
                if(!tail||!pipes)throw new InvalidDataException("812 rear data missing");
                using(var a=new BinaryReader(new MemoryStream(tail.bytes,false)))
                    lampFine=ReadLamp(a,race);
                using(var b=new BinaryReader(new MemoryStream(pipes.bytes,false)))
                    outletFine=R10Fleet.Decode(b,"812 rolled outlets");
                ready=lampFine&&outletFine;
                Debug.Log($"R177 rear ready race={race} lamps={lampFine.GetIndexCount(0)/3} aero={outletFine.GetIndexCount(0)/3}");
            }catch(Exception e){
                failed=true;Debug.LogWarning("R177 rear fallback "+e.Message);
            }finally{
                if(tail)Resources.UnloadAsset(tail);
                if(pipes)Resources.UnloadAsset(pipes);
            }
        }

        void Select(bool fine)
        {
            if(high==fine)return;
            high=fine;
            if(lamp)lamp.sharedMesh=fine?lampFine:lampBase;
            if(outlet)outlet.sharedMesh=fine?outletFine:outletBase;
            Debug.Log($"R177 rear tier race={race} near={fine}");
        }
        void Start()
        {
            // Prepare before racing. Switching between the cockpit and chase
            // camera then only exchanges references to already uploaded meshes.
            if(!XRSettings.isDeviceActive&&!(race?R174Detail.DriveXR:R174Detail.GalleryXR))
                Prepare();
        }
        void LateUpdate()
        {
            if(!ready||failed||!lamp||!outlet)return;
            bool near=false;
            if(!XRSettings.isDeviceActive){
                if(!race)near=!R174Detail.GalleryXR&&R174Detail.ExhibitLevel(0)==0;
                else if(!R174Detail.DriveXR&&!R174Detail.PlayerCabin&&R160Quality.Tier>=2&&
                        R174Detail.PlayerSlot==0&&director&&director.ActiveCamera){
                    Vector3 d=director.ActiveCamera.transform.position-root.position;
                    near=d.sqrMagnitude<(high?196f:144f);
                }
            }
            Select(near);
        }
        void OnDisable()=>Select(false);
        void OnDestroy(){
            if(lampFine)Destroy(lampFine);
            if(outletFine)Destroy(outletFine);
        }
    }
}
