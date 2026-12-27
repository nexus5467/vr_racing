using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing.Desktop
{
    // NEW R14.30. One motor per active driver. No blade transforms or
    // per-eye histories. Both eyes sample the same stroke on curved glass.
    public static class R170Glass
    {
        static readonly int Wipe=Shader.PropertyToID("_R170Wipe");
        static readonly int Film=Shader.PropertyToID("_R170Film");
        static readonly string[] Labels={"自动","关闭","间歇","常速","高速"};
        static int mode,frame=-1;
        static float period,previous,gap,parked,clock,air;
        public static int Mode { get=>mode; set=>mode=Mathf.Clamp(value,0,4); }
        public static float Water {get;private set;}
        public static float Phase {get;private set;}
        public static bool Moving {get;private set;}
        public static bool Fast=>period<1;
        public static int Sweeps {get;private set;}

        internal static void Reset()
        {
            period=previous=1; gap=parked=30; clock=Water=Phase=air=0;
            Sweeps=0; Moving=false; frame=-1;
            Shader.SetGlobalVector(Film,Vector4.zero);
            Shader.SetGlobalVector(Wipe,new Vector4(0,1,1,30));
        }

        internal static void Tick(float speedKph,bool cockpit)
        {
            if(frame==Time.frameCount)return;
            frame=Time.frameCount;
            var kb=Keyboard.current;
            if(kb!=null&&kb.iKey.wasPressedThisFrame){
                Mode=(Mode+1)%5;
                R164Race.Toast("雨刮    "+Labels[Mode]);
            }
            float dt=Time.deltaTime;
            float rain=Mathf.Clamp01(R170Weather.Rain);
            air=Mathf.MoveTowards(air,Mathf.Clamp01(speedKph/154f),dt*.88f);
            // Runoff continues after entering cover. The last stroke parks
            // below the sightline instead of freezing across the driver's view.
            float target=Mathf.Clamp01(rain*(1.18f+.21f*air));
            Water=Mathf.MoveTowards(Water,target,dt*(target>Water?.83f:.21f+.15f*air));
            clock+=dt*(.76f+.49f*rain+.51f*air);
            float load=rain*(1+.31f*air);
            bool auto=Mode==0;
            bool demand=auto?load>.055f:Mode!=1;
            bool fast=auto?load>.76f:Mode==4;
            float pause=auto?Mathf.Lerp(3.45f,0,Mathf.InverseLerp(.08f,.57f,load)):(Mode==2?2.34f:0);
            if(Moving){
                Phase+=dt/period;
                if(Phase>=1){
                    parked=(Phase-1)*period;
                    previous=period; Phase=0; Moving=false; Sweeps++;
                }
            }else parked=Mathf.Min(30,parked+dt);
            if(!Moving&&demand&&parked>=pause){
                gap=parked;
                // A speed change takes effect only at bottom dead centre.
                period=fast?.78f:1.26f;
                Phase=Mathf.Max(0,parked-pause)/period;
                if(parked-pause>dt+.0001f)Phase=0;
                Moving=true;
            }
            Shader.SetGlobalVector(Wipe,new Vector4(Phase,period,previous,Moving?gap:parked));
            Shader.SetGlobalVector(Film,new Vector4(Water,air,clock,cockpit&&(Moving||Water>.001f)?1:0));
        }
    }
}
