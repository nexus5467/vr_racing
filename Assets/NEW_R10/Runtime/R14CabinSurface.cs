using UnityEngine;

namespace VRRacing.Desktop
{
    // Keep shared project textures referenced in the player without duplicating their data.
    public sealed class R14CabinSurface : ScriptableObject
    {
        public Texture2D hide, metal, rubber;
        static readonly int Hide = Shader.PropertyToID("_R14HideNR");
        static readonly int Alloy = Shader.PropertyToID("_R14MetalNR");
        static readonly int Grip = Shader.PropertyToID("_R14RubberNR");
        static readonly int Ready = Shader.PropertyToID("_R14MapsReady");

        // Lazy, shared by an exhibition and a concurrently loading driver.
        static Texture2D pebble;
        static int owners;
        static readonly int Pebble=Shader.PropertyToID("_R176Hide");
        static readonly int Enabled=Shader.PropertyToID("_R176HideReady");
        public static bool AcquireHide(){
            if(!pebble){
                var src=Resources.Load<TextAsset>("R176Hide");
                if(!src)return false;
                var pixels=src.GetData<byte>();
                if(pixels.Length!=512*512*4){Resources.UnloadAsset(src);return false;}
                pebble=new Texture2D(512,512,TextureFormat.RGBA32,true,true){
                    name="R176 embossed hide",wrapMode=TextureWrapMode.Repeat,
                    filterMode=FilterMode.Trilinear,anisoLevel=2,hideFlags=HideFlags.DontSave
                };
                pebble.SetPixelData(pixels,0);pebble.Apply(true,true);
                Resources.UnloadAsset(src);owners=0;
                Debug.Log("R176 Hide 512x512 linear shared");
            }
            owners++;
            Shader.SetGlobalTexture(Pebble,pebble);Shader.SetGlobalFloat(Enabled,1);
            return true;
        }
        public static void ReleaseHide(){
            if(owners<=0||--owners>0)return;
            Shader.SetGlobalFloat(Enabled,0);Shader.SetGlobalTexture(Pebble,null);
            if(pebble)Destroy(pebble);
            pebble=null;
        }

        public static void Bind()
        {
            var maps = Resources.Load<R14CabinSurface>("R14Interior");
            if (!maps || !maps.hide || !maps.metal || !maps.rubber)
            {
                Clear();
                Debug.LogWarning("R14 cabin detail maps missing. Falling back to the base grain.");
                return;
            }

            Shader.SetGlobalTexture(Hide, maps.hide);
            Shader.SetGlobalTexture(Alloy, maps.metal);
            Shader.SetGlobalTexture(Grip, maps.rubber);
            Shader.SetGlobalFloat(Ready, 1);
            Debug.Log($"R14 materials ready {maps.hide.width}/{maps.metal.width}/{maps.rubber.width}");
        }

        public static void Clear()
        {
            Shader.SetGlobalFloat(Ready, 0);
            Shader.SetGlobalTexture(Hide, null);
            Shader.SetGlobalTexture(Alloy, null);
            Shader.SetGlobalTexture(Grip, null);
        }

#if UNITY_EDITOR
        public static void Prepare()
        {
            const string dst = "Assets/NEW_R10/Resources/R14Interior.asset";
            var maps = UnityEditor.AssetDatabase.LoadAssetAtPath<R14CabinSurface>(dst);
            if (!maps)
            {
                maps = CreateInstance<R14CabinSurface>();
                UnityEditor.AssetDatabase.CreateAsset(maps, dst);
            }
            const string src = "Assets/NEW_R08/Maps/";
            maps.hide = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(src + "leather_white_NR.asset");
            maps.metal = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(src + "Metal032_NR.asset");
            maps.rubber = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(src + "Rubber004_NR.asset");
            if (!maps.hide || !maps.metal || !maps.rubber) throw new System.IO.InvalidDataException(src);
            UnityEditor.EditorUtility.SetDirty(maps);
            UnityEditor.AssetDatabase.SaveAssets();
        }
#endif
    }
}
