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
            }
        }
    }
}
