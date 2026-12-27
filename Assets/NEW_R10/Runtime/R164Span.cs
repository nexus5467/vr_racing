using UnityEngine;
namespace VRRacing.Desktop
{
    // NEW R14.25. The build keeps one exact visual shell per variant.
    // Colliders, seams, scripts and roadway meshes stay in the scene.
    public sealed class R164Span : MonoBehaviour
    {
        [System.Serializable]
        public struct Placement {
            public GameObject source;
            public string label;
            public Vector3 position,scale;
            public Quaternion rotation;
            public bool reuse;
        }
        [HideInInspector] public Placement[] pieces;
        int cursor;
        PlayerVehicleSwitcher roster;
        double begin;
        public bool Complete=>pieces==null;
        void Start(){
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            begin=R161Trace.Now;
        }
        void Update(){
            bool near=!roster || !roster.CurrentCar || roster.CurrentCar.transform.position.x < -1350;
            int n=pieces==null?0:pieces.Length;
            // R14.28. Budget cloning while the ramp is still far away.
            // Always complete immediately at the final visibility threshold.
            int start=cursor;
            int end=near?n:Mathf.Min(n,cursor+18);
            double until=Time.realtimeSinceStartupAsDouble+.00062;
            while(cursor<end){
                var p=pieces[cursor++];
                GameObject go=p.source;
                if(!p.reuse){
                    go=Instantiate(go,transform,false);
                    go.name=p.label;
                    var t=go.transform;
                    t.SetLocalPositionAndRotation(p.position,p.rotation);
                    t.localScale=p.scale;
                }
                go.SetActive(true);
                if(!near && (cursor-start)%4==0 && Time.realtimeSinceStartupAsDouble>=until)break;
            }
            if(cursor>=n){
                enabled=false;pieces=null;
                R161Trace.End("bridge.lods",begin,n);
                StartCoroutine(PrimeDeck());
            }
        }

        // R14.32. Prime the bridge's actual material variants using a
        // zero-area mesh on the driver camera during final grid setup.
        System.Collections.IEnumerator PrimeDeck(){
            var race=R164Race.Current;
            var view=FindObjectOfType<XrViewDirector>();
            if(!race||race.Started||!view||!view.ActiveCamera)yield break;
            var rs=new System.Collections.Generic.List<MeshRenderer>(1100);
            var seen=new System.Collections.Generic.HashSet<Material>();
            var unique=new System.Collections.Generic.HashSet<string>();
            var slots=new System.Collections.Generic.List<Material>(4);
            // R14.33. Cable stays, the roadway and the water plane are siblings
            // of the packed decorations. Include their actual material variants.
            var scene=gameObject.scene;
            if(!scene.isLoaded)yield break;
            var extra=new System.Collections.Generic.List<MeshRenderer>(192);
            foreach(var root in scene.GetRootGameObjects()){
                if(!root||(root.name!="Bridge_CableStayed"&&root.name!="Sea_Surface_Bridge"))continue;
                root.GetComponentsInChildren(true,extra);
                rs.AddRange(extra);
            }
            R161Trace.End("bridge.core",R161Trace.Now,rs.Count);
            GetComponentsInChildren(true,extra);
            rs.AddRange(extra);
            var mesh=new Mesh{name="R172 bridge pipeline primer"};
            mesh.vertices=new[]{Vector3.zero,Vector3.zero,Vector3.zero};
            mesh.normals=new[]{Vector3.up,Vector3.up,Vector3.up};
            mesh.tangents=new[]{new Vector4(1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,0,1)};
            mesh.uv=new[]{Vector2.zero,Vector2.zero,Vector2.zero};
            mesh.triangles=new[]{0,1,2};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*.1f);
            mesh.UploadMeshData(true);
            int scan=0,n=0;
            try{
                foreach(var r in rs){
                    if(++scan>=100){scan=0;yield return null;}
                    if(!race||race.Started||!view||!view.ActiveCamera)yield break;
                    if(!r)continue;
                    r.GetSharedMaterials(slots);
                    foreach(var m in slots){
                        if(!m||!seen.Add(m)||!m.shader||!m.shader.isSupported)continue;
                        if(!unique.Add(m.shader.name+"|"+string.Join(";",m.shaderKeywords)))continue;
                        var cam=view.ActiveCamera;var basis=cam.transform;
                        Graphics.DrawMesh(mesh,Matrix4x4.TRS(basis.position+basis.forward*2,basis.rotation,Vector3.one),
                            m,0,cam,0,null,UnityEngine.Rendering.ShadowCastingMode.Off,true,null,UnityEngine.Rendering.LightProbeUsage.Off);
                        ++n;yield return null;
                        if(n>=24||!race||race.Started||!view||!view.ActiveCamera)yield break;
                    }
                }
            }finally{
                if(mesh)Destroy(mesh);
                R161Trace.End("bridge.primed",R161Trace.Now,n);
            }
        }
    }
}
