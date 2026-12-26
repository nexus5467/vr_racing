using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    // Added to the temporary Windows player race scene by R162OceanBuild.
    // Holds only references, never a copy of the texture data. No camera,
    // material, light, shader override or per-frame work.
    public sealed class R163ReefPages : MonoBehaviour
    {
        [HideInInspector] public Texture2D[] pages;
        [HideInInspector] public Material[] palette;
        void OnEnable(){
            SceneManager.sceneLoaded+=Loaded;
        }
        void OnDisable(){
            SceneManager.sceneLoaded-=Loaded;
        }
        void Loaded(Scene scene,LoadSceneMode mode){
            if(scene.name!="Ocean_Tunnel_Track")return;
            // The additive scene now owns all of these references.
            pages=null;palette=null;
            enabled=false;
        }
    }
}
