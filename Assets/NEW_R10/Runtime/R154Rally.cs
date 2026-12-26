using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing.Desktop
{
    // The preference lasts for this play session, including the change of scene
    // between browsing and driving, and survives switching to another car and back.
    [DefaultExecutionOrder(1960)]
    public sealed class R154Rally : MonoBehaviour
    {
        public const int Slot=5;
        public enum Choice { Auto, Mounted, Removed }
        public static Choice Mode {get; private set;}
        public static string Label=>Mode==Choice.Auto?"自动":Mode==Choice.Mounted?"已装":"已卸";
        public static R154Rally Current {get; private set;}
        public R154Pod Pod {get; private set;}
        R153Lamps lamps;
        bool night;
        float hintUntil;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession(){Mode=Choice.Auto;Current=null;}
        public static void Fit(Transform root,MeshRenderer optics,List<Renderer> exterior=null){
            if(root.TryGetComponent<R154Rally>(out var prior)){prior.Register(exterior);return;}
            R154Livery.Fit(root);
            var pod=R154Pod.Fit(root,optics);
            if(!pod){Debug.LogWarning("R154 missing rally attachment");return;}
            var kit=root.gameObject.AddComponent<R154Rally>();
            kit.Pod=pod;kit.lamps=root.GetComponent<R153Lamps>();
            kit.Register(exterior);
            // The legacy damage scan uses MeshFilter.mesh, cloning even unreadable
            // display pieces. Skip only the new non-deformable geometry.
            if(exterior!=null&&root.TryGetComponent<PG.VehicleDamageController>(out var damage)){
                void FixedPart(MeshRenderer part){
                    if(!part)return;
                    var filter=part.GetComponent<MeshFilter>();
                    if(filter&&!damage.IgnoreDeformMeshes.Contains(filter))damage.IgnoreDeformMeshes.Add(filter);
                }
                FixedPart(pod.Hardware);FixedPart(pod.Emitters);FixedPart(optics);
                if(root.TryGetComponent<R154Gear>(out var gear)){
                    FixedPart(gear.Guards);
                    foreach(var wheel in gear.Wheels)FixedPart(wheel);
                }
            }
            kit.Sync();
            Debug.Log($"R154 split {pod.BodyTriangles}/{pod.OpticTriangles} retired={pod.MudTriangles} mode={Mode} mounted={pod.Mounted}");
        }
        void Register(List<Renderer> exterior){
            R154Gear.Fit(transform,exterior);
            if(exterior==null)return;
            if(Pod.Hardware&&!exterior.Contains(Pod.Hardware))exterior.Add(Pod.Hardware);
            if(Pod.Emitters&&!exterior.Contains(Pod.Emitters))exterior.Add(Pod.Emitters);
        }
        void OnEnable(){Current=this;}
        void OnDisable(){if(Current==this)Current=null;}
        public static bool KeyPressed(){
            var k=Keyboard.current;var pad=Gamepad.current;
            return (k!=null&&k.kKey.wasPressedThisFrame)||(pad!=null&&pad.buttonNorth.wasPressedThisFrame);
        }
        public void Choose(Choice choice){
            Mode=choice;Sync();
            if(lamps)hintUntil=Time.unscaledTime+2.4f;
        }
        public void Cycle(){
            // From automatic, a single tap always gives a visible change.
            var first=night?Choice.Removed:Choice.Mounted;
            Choose(Mode==Choice.Auto?first:Mode==first?(night?Choice.Mounted:Choice.Removed):Choice.Auto);
        }
        void Sync(){
            if(lamps){
                float intensity=lamps.Signals.x;
                if(intensity>.65f)night=true;
                else if(intensity<.35f)night=false;
            }
            bool show=Mode==Choice.Mounted||(Mode==Choice.Auto&&night);
            if(Pod.Mounted!=show)Pod.SetMounted(show);
        }
        void LateUpdate(){
            if(!lamps)return;
            Sync();
            if(KeyPressed())Cycle();
        }
        public void Hint(){
            if(!lamps||Time.unscaledTime>=hintUntil)return;
            GUI.Box(new Rect(18,56,300,32),Mode==Choice.Auto?"K   /   RALLY LIGHTS     AUTO":
                Mode==Choice.Removed?"K   /   RALLY LIGHTS     OFF":"K   /   RALLY LIGHTS     FITTED");
        }
    }
}
