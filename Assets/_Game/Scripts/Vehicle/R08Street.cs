using System.Collections.Generic;
using UnityEngine;

namespace VRRacing.Finale
{
    [DisallowMultipleComponent]
    public sealed class R08Street : MonoBehaviour
    {
        public Texture2D[] facades;
        public Transform driver;
        public bool activeAtStart=true;
        readonly List<Texture2D> leased=new List<Texture2D>();
        bool active;
        void OnEnable(){if(activeAtStart)Prime();}
        void Prime()
        {
            if(facades!=null)foreach(var t in facades)
            {
                if(!t||!t.streamingMipmaps||t.IsRequestedMipmapLevelLoaded()&&t.loadedMipmapLevel<=1)continue;
                t.requestedMipmapLevel=t.width>1024?1:0;
                leased.Add(t);
            }
            active=true;
        }
        void OnDisable()
        {
            foreach(var t in leased)if(t)t.ClearRequestedMipmapLevel();
            leased.Clear();
            active=false;
        }
        void LateUpdate()
        {
            if(!driver||!driver.gameObject.activeInHierarchy){
                var c=Camera.main;
                if(!c)return;
                driver=c.transform;
            }
            var p=driver.position;
            float d=(p-new Vector3(1420,3,390)).sqrMagnitude;
            if(active&&d>950*950)OnDisable();
            else if(!active&&d<750*750)Prime();
        }
    }
}
