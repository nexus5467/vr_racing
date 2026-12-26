using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // The light modules are fitted in stand-local space, including the offsets
    // of the imported shells. Only one draw per car for all rear emitters.
    public sealed class R152Tail : MonoBehaviour
    {
        readonly List<Object> owned=new List<Object>();
        readonly List<MeshRenderer> lamps=new List<MeshRenderer>();
        Transform view;
        float next;

        public void Setup(R147Catalogue book,Transform eye)
        {
            view=eye;
            Shader shader=Resources.Load<Shader>("R152Tail");
            var fit=Resources.Load<TextAsset>("R152TailFit");
            if(!shader||!fit){Debug.LogError("R152 rear optic assets missing");return;}
            var material=new Material(shader){name="R152 rear optics"};
            owned.Add(material);
            using(var input=new BinaryReader(new MemoryStream(fit.bytes,false))){
                for(int k=0;k<book.cars.Length&&k<12;k++){
                    int count=input.ReadInt32(),length=input.ReadInt32();
                    if(count<3||count>65535||length<3||length>300000||length%3!=0)
                        throw new InvalidDataException("R152 rear optics "+k);
                    var p=new Vector3[count];
                    var optic=new Vector3[count];
                    for(int j=0;j<count;j++){
                        p[j]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                        optic[j]=new Vector3(input.ReadSingle(),input.ReadSingle(),k);
                    }
                    var t=new int[length];
                    for(int j=0;j<length;j++)t[j]=input.ReadUInt16();
                    var mesh=new Mesh{name="Rear lens carriers "+k};
                    owned.Add(mesh);
                    mesh.vertices=p;
                    mesh.SetUVs(0,optic);
                    mesh.triangles=t;
                    mesh.RecalculateNormals();
                    mesh.UploadMeshData(true);
                    var part=new GameObject(mesh.name);
                    part.transform.SetParent(book.cars[k].root,false);
                    part.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=part.AddComponent<MeshRenderer>();
                    r.sharedMaterial=material;
                    r.shadowCastingMode=ShadowCastingMode.Off;
                    r.lightProbeUsage=LightProbeUsage.Off;
                    r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    r.receiveShadows=false;
                    lamps.Add(r);
                }
            }
            Resources.UnloadAsset(fit);
            LateUpdate();
        }

        void LateUpdate()
        {
            if(!view||Time.unscaledTime<next)return;
            next=Time.unscaledTime+.18f;
            var p=view.position;
            foreach(var r in lamps){
                if(!r)continue;
                r.enabled=(r.bounds.center-p).sqrMagnitude<(r.enabled?256f:196f);
            }
        }

        void OnDestroy()
        {
            foreach(var part in lamps)if(part)Destroy(part.gameObject);
            foreach(var asset in owned)if(asset)Destroy(asset);
        }
    }
}
