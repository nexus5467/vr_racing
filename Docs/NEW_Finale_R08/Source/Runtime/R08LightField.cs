using UnityEngine;
namespace VRRacing.Finale
{
    [ExecuteAlways,DisallowMultipleComponent]
    public class R08LightField:MonoBehaviour
    {
        public Texture2D weather,snow,snowNormal,ice,iceNormal,peak,city,dock;
        public bool economy;
        public GameObject mist;
        public bool freezeWind;
        [Range(0,630)] public float previewTime;
        Matrix4x4 prior;
        bool previous;

        void OnEnable(){Apply();}
        public void Apply()
        {
            Shader.SetGlobalTexture("_R08Weather",weather);
            Shader.SetGlobalTexture("_R08Snow",snow);
            Shader.SetGlobalTexture("_R08SnowNR",snowNormal);
            Shader.SetGlobalTexture("_R08Ice",ice);
            Shader.SetGlobalTexture("_R08IceNR",iceNormal);
            Shader.SetGlobalTexture("_R08ShadowPeak",peak);
            Shader.SetGlobalTexture("_R08ShadowCity",city);
            Shader.SetGlobalTexture("_R08ShadowDock",dock);
            prior=transform.worldToLocalMatrix;
            Shader.SetGlobalMatrix("_R08WorldToRoute",prior);
            Shader.SetGlobalFloat("_R08Lean",economy?1f:0f);
            previous=economy;
            if(mist&&mist.activeSelf==economy)mist.SetActive(!economy);
            Tick();
        }
        void Tick() => Shader.SetGlobalFloat("_R08Clock",freezeWind||!Application.isPlaying ? previewTime:Time.time);
        void LateUpdate()
        {
            if(previous!=economy || prior!=transform.worldToLocalMatrix)Apply();
            else Tick();
        }
    }
}
