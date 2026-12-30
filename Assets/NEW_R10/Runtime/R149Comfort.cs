using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace VRRacing.Desktop
{
    // Stereo full-viewport fade. A nearby canvas can clip one eye at wide fields of view.
    public sealed class R149Comfort : MonoBehaviour
    {
        Material mat,letters;
        Mesh mesh;
        MeshRenderer draw;
        Transform anchor;
        GameObject card;
        Text label;
        Font font;
        public float Opacity {get;private set;}
        public static R149Comfort Create(Camera eye){
            var go=new GameObject("R149 binocular transition");
            go.transform.SetParent(eye.transform,false);go.transform.localPosition=Vector3.forward*1.3f;
            var v=go.AddComponent<R149Comfort>();
            v.anchor=eye.transform;
            v.mesh=new Mesh{name="Both eyes"};
            v.mesh.vertices=new[]{new Vector3(-1,-1),new Vector3(-1,3),new Vector3(3,-1)};
            v.mesh.triangles=new[]{0,1,2};v.mesh.bounds=new Bounds(Vector3.zero,Vector3.one*8);
            v.mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh=v.mesh;
            v.mat=new Material(Resources.Load<Shader>("R149Comfort"));
            v.draw=go.AddComponent<MeshRenderer>();
            v.draw.shadowCastingMode=ShadowCastingMode.Off;v.draw.receiveShadows=false;
            v.draw.lightProbeUsage=LightProbeUsage.Off;v.draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
            v.draw.allowOcclusionWhenDynamic=false;v.draw.sharedMaterial=v.mat;v.draw.sortingOrder=32500;
            v.draw.enabled=false;
            return v;
        }
        // Dedicated instance on the headset only. A straight road has no
        // fullscreen draw. Transition instances still use Cover unchanged.
        static readonly int Edge = Shader.PropertyToID("_Turn");
        public void Turn(float strength){
            strength*=R196Settings.Shade;
            bool on=strength>.001f;
            if(draw.enabled!=on)draw.enabled=on;
            if(on)mat.SetFloat(Edge,Mathf.Min(strength,1.18f)*.54f);
        }
        public void Cover(float alpha){
            Opacity=Mathf.Clamp01(alpha);
            draw.enabled=Opacity>.0001f;
            if(draw.enabled)mat.SetFloat("_Fade",Opacity);
        }
        // Fix the prompt in the room at a readable distance. No screen-space UI in the headset.
        public void Prompt(string message){
            if(string.IsNullOrEmpty(message)){if(card)card.SetActive(false);return;}
            if(!card){
                card=new GameObject("R149 instructions",typeof(RectTransform),typeof(Canvas),typeof(Image));
                var c=card.GetComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;
                c.worldCamera=anchor.GetComponent<Camera>();
                var rect=(RectTransform)card.transform;
                rect.sizeDelta=new Vector2(1000,166);rect.localScale=Vector3.one*.00093f;
                c.sortingOrder=30800;
                letters=new Material(Resources.Load<Shader>("R149Text"));
                var bg=card.GetComponent<Image>();bg.material=letters;bg.color=new Color32(7,17,23,225);bg.raycastTarget=false;
                font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},42);
                var g=new GameObject("Instructions",typeof(RectTransform),typeof(Text));
                label=g.GetComponent<Text>();label.transform.SetParent(card.transform,false);
                label.rectTransform.sizeDelta=new Vector2(982,155);
                label.material=letters;label.font=font;label.fontSize=44;label.alignment=TextAnchor.MiddleCenter;label.supportRichText=true;
                label.color=new Color32(239,251,247,255);label.raycastTarget=false;
            }
            if(card.activeSelf&&label.text==message)return;
            card.SetActive(true);label.text=message;
            var heading=Quaternion.Euler(0,anchor.eulerAngles.y,0);
            var pos=anchor.position+heading*new Vector3(0,.048f,1.55f);
            card.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(pos-anchor.position));
        }
        void LateUpdate(){
            if(!card||!card.activeSelf||!anchor)return;
            // A world-locked sign must never turn into a near-eye surface
            // when the visitor keeps walking towards it.
            if((card.transform.position-anchor.position).sqrMagnitude<1.08f*1.08f)
                card.SetActive(false);
        }
        void OnDestroy(){
            if(card)Destroy(card);if(font)Destroy(font);
            if(letters)Destroy(letters);if(mat)Destroy(mat);if(mesh)Destroy(mesh);
        }
    }
}
