using UnityEngine;
using System;
namespace VRRacing.Desktop
{
    // Static copies of visible transforms only. No wheel simulation, audio, AI or driver scripts in the hall.
    public sealed class R147Catalogue : MonoBehaviour
    {
        [Serializable] public sealed class Entry {
            public Transform root;
            public string prefab;
            public Vector3[] wheels;
            public Vector3 seat;
            public Vector3 half;
        }
        public Entry[] cars;
        void Awake(){
            R170Transit.PrepareDisplay();
            gameObject.AddComponent<R147Showroom>();
        }
        public static int Requested { get; private set; }=-1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSelection(){Requested=-1;}
        public void Choose(int index){
            if(index>=0&&index<cars.Length)Requested=index;
        }
        public static int Consume(GameObject[] options){
            int n=Requested;Requested=-1;
            if(n<0||options==null||n>=options.Length||!options[n])return -1;
            return n;
        }
    }
}
