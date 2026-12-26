using UnityEngine;

namespace VRRacing.Desktop
{
    // Isolate the two body materials before the cockpit/hinge snapshots them.
    // No global selection flag, extra geometry or per-frame renderer work.
    [DisallowMultipleComponent]
    public sealed class R154Livery : MonoBehaviour
    {
        const string Keyword="_R154_LIVERY";
        Material white,bands;

        public static void Fit(Transform root){
            if(!root)return;
            foreach(var body in root.GetComponentsInChildren<MeshFilter>()){
                if(body.name!="Body")continue;
                var mesh=body.sharedMesh;
                // The race damage controller may have instantiated the original
                // mesh before binding. The exhibit still references the asset.
                if(!mesh||(mesh.name!="RallyHatchback_Body"&&mesh.name!="RallyHatchback_Body Instance")||
                   mesh.vertexCount!=90848||mesh.subMeshCount!=18||
                   mesh.GetIndexCount(0)!=83880||mesh.GetIndexCount(17)!=1104)continue;
                if(!body.TryGetComponent<MeshRenderer>(out var renderer)||body.GetComponent<R154Livery>())return;
                var slots=renderer.sharedMaterials;
                if(slots.Length!=18||!slots[0]||!slots[17]||slots[0].shader!=slots[17].shader||
                    !slots[0].HasProperty("_R154Band"))return;
                var kit=body.gameObject.AddComponent<R154Livery>();
                slots[0]=kit.white=Copy(slots[0],0);
                slots[17]=kit.bands=Copy(slots[17],1);
                renderer.sharedMaterials=slots;
                Debug.Log("R154 Rally 06 fitted "+kit.white.shader.name);
                return;
            }
        }

        static Material Copy(Material source,float stripe){
            var m=new Material(source){name=source.name};
            m.SetFloat("_R154Band",stripe);
            m.EnableKeyword(Keyword);
            return m;
        }

        void OnDestroy(){
            if(white)Destroy(white);
            if(bands)Destroy(bands);
        }
    }
}
