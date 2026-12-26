using UnityEngine;

namespace VRRacing.Desktop
{
    // Only the removable steering rim changes at inspection distance.
    // The donor steering switch pods and its segmented LED lens remain in place.
    public sealed class R150Sport : MonoBehaviour
    {
        MeshFilter shaft, seam;
        Mesh stock, rimless, originalStitches, legends;
        Renderer grip;
        bool wasHidden;
        public static void SportGrip(Transform pivot, bool show)
        {
            if(!pivot)return;
            if(!pivot.TryGetComponent<R150Sport>(out var item)){
                if(!show)return;
                item=pivot.gameObject.AddComponent<R150Sport>();
                item.Bind(pivot);
            }
            item.Display(show);
        }
        void Bind(Transform pivot)
        {
            grip=System.Array.Find(pivot.GetComponentsInChildren<Renderer>(true),r=>r.name=="Wheel_Rim");
            if(grip)wasHidden=grip.forceRenderingOff;
            if(!pivot.TryGetComponent(out shaft))return;
            stock=shaft.sharedMesh;
            if(!stock || !stock.isReadable || stock.subMeshCount<2 || stock.GetIndexCount(1)!=2304)return;
            rimless=Instantiate(stock);
            rimless.SetTriangles(System.Array.Empty<int>(),1,false);
            rimless.UploadMeshData(true);
            seam=System.Array.Find(pivot.GetComponentsInChildren<MeshFilter>(true),f=>f.name=="Wheel_Lacing");
            if(!seam)return;
            originalStitches=seam.sharedMesh;
            if(originalStitches&&originalStitches.isReadable&&originalStitches.subMeshCount==6)
                legends=R12Coach.KeepLegends(originalStitches);
        }
        void Display(bool show)
        {
            if(grip)grip.forceRenderingOff=show||wasHidden;
            if(shaft&&rimless)shaft.sharedMesh=show?rimless:stock;
            if(seam&&legends)seam.sharedMesh=show?legends:originalStitches;
        }
        void OnDestroy()
        {
            Display(false);
            if(rimless)Destroy(rimless);
            if(legends)Destroy(legends);
        }
    }
}
