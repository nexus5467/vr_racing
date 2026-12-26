using UnityEngine;
namespace VRRacing.Desktop
{
    // Win64 build decor only. Bridge physics, signage, camera and scene
    // handoff all remain synchronous. Reach the seam with every LOD ready.
    public sealed class R164Span : MonoBehaviour
    {
        [HideInInspector] public GameObject[] pieces;
        int cursor;
        PlayerVehicleSwitcher roster;
        double begin;
        void Start(){
            roster=FindObjectOfType<PlayerVehicleSwitcher>();
            begin=R161Trace.Now;
        }
        void Update(){
            bool near=!roster || !roster.CurrentCar || roster.CurrentCar.transform.position.x < -1350;
            int n=pieces==null?0:pieces.Length;
            int end=near?n:Mathf.Min(n,cursor+24);
            while(cursor<end){
                var go=pieces[cursor++];
                if(go)go.SetActive(true);
            }
            if(cursor>=n){
                enabled=false;pieces=null;
                R161Trace.End("bridge.lods",begin,n);
            }
        }
    }
}
