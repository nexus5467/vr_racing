// NEW R14.35. Fixed glass in the open 812 exhibit only. The two replacement
// meshes are baked in exhibit-root coordinates with the donor's measured offset.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    public static class R175Crystal
    {
        static bool Cover(int id)=>(id>=39249&&id<=39568)||(id>=39678&&id<=39997);
        public static void Install(Transform chassis,Mesh trim,List<UnityEngine.Object> owned){
            if(chassis)R148Door.Mount812(chassis,owned);
            if(!chassis||!chassis.parent||!trim||!trim.isReadable||
               trim.vertexCount!=45471||trim.subMeshCount!=22)return;
            var optics=Resources.Load<Shader>("R175Crystal");
            if(!optics||!optics.isSupported)return;
            var source=Resources.Load<TextAsset>("R175CrystalData");
            if(!source)return;
            Mesh cover,glass;
            try{
                using(var input=new BinaryReader(new MemoryStream(source.bytes,false))){
                    cover=R10Fleet.Decode(input,"812 moulded lamp shells");owned.Add(cover);
                    glass=R10Fleet.Decode(input,"812 laminated screen");owned.Add(glass);
                    if(input.BaseStream.Position!=input.BaseStream.Length)return;
                }
            }catch(Exception e){Debug.LogWarning("R175 keeping stock glass "+e.Message);return;}
            finally{Resources.UnloadAsset(source);}
            var surface=new Material(optics){name="812 optical edges"};
            owned.Add(surface);
            void Place(Mesh mesh){
                var go=new GameObject(mesh.name){layer=chassis.gameObject.layer};
                go.transform.SetParent(chassis.parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var draw=go.AddComponent<MeshRenderer>();
                draw.sharedMaterial=surface;
                draw.shadowCastingMode=ShadowCastingMode.Off;
                draw.receiveShadows=false;
                draw.lightProbeUsage=LightProbeUsage.Off;
                draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            // Only remove triangles from the calibrated pair of front covers.
            // The rear quarter panels share the same transparent material slot.
            var old=trim.GetTriangles(15);
            var keep=new List<int>(old.Length);int left=0,right=0;
            for(int i=0;i<old.Length;i+=3){
                if(Cover(old[i])&&Cover(old[i+1])&&Cover(old[i+2])){
                    if(old[i]<39569)left++;else right++;
                }else{keep.Add(old[i]);keep.Add(old[i+1]);keep.Add(old[i+2]);}
            }
            bool valid=left==330&&right==329;
            if(valid){trim.SetTriangles(keep,15,false);Place(cover);}
            bool mounted=false;
            foreach(var filter in chassis.GetComponentsInChildren<MeshFilter>(true)){
                if(filter.name!="windshield_car")continue;
                var original=filter.sharedMesh;
                if(!original||!original.isReadable||original.vertexCount!=306||original.subMeshCount!=2||
                   original.GetIndexCount(0)!=936||original.GetIndexCount(1)!=408)continue;
                var insert=UnityEngine.Object.Instantiate(original);
                owned.Add(insert);insert.name="812 lower scuttle";
                insert.SetTriangles(Array.Empty<int>(),0,false);
                insert.UploadMeshData(true);
                filter.sharedMesh=insert;Place(glass);mounted=true;break;
            }
            Debug.Log("R175 Crystal covers="+valid+" source="+left+"/"+right+" windscreen="+mounted);
        }
    }
}
