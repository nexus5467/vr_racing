using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.30. One weather clock per race, shared by all wheels, AI and eyes.
    public static class R170Weather
    {
        const string Key="VRRacing.R170.Weather";
        static readonly string[] Names={"干地","微雨","大雨","动态","城市雨夜"};
        static readonly float[] evacuation={.91f,.94f,1.01f,.90f,1.12f,1.17f,1.02f,.86f,.93f,1.08f,1.02f,1.06f};
        static readonly float[] side=new float[4],forward=new float[4],spray=new float[4];
        static bool loaded;
        static int mode;
        static float storm,film;
        public static int Mode {get{Init();return mode;}}
        public static string Name=>Names[Mode];
        public static float Rain {get;private set;}
        public static float Wet {get;private set;}
        public static float Puddle {get;private set;}
        public static int AiChecks {get;private set;}
        public static int AiYields {get;internal set;}
        public static float GripAt(int wheel)=>(uint)wheel<4&&side[wheel]>0?side[wheel]:1;
        public static float LongitudinalAt(int wheel)=>(uint)wheel<4&&forward[wheel]>0?forward[wheel]:1;
        public static float DrainAt(int wheel)=>(uint)wheel<4?spray[wheel]:0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            loaded=false;mode=0;Rain=Wet=Puddle=storm=film=0;
            Begin();
        }
        internal static void Begin(){
            if(loaded)Preset();
            AiChecks=AiYields=0;
            for(int j=0;j<4;j++)ResetWheel(j);
        }
        static void Init(){
            if(loaded)return;
            loaded=true;
            mode=R164Race.Isolated?0:Mathf.Clamp(PlayerPrefs.GetInt(Key,0),0,R171Event.WeatherCount-1);
            Preset();
        }
        static void Preset(){
            storm=mode==1?.35f:(mode==2||mode==R171Event.Night)?1:0;
            film=storm;
            Publish(1);
        }
        public static void SetMode(int selection,bool save){
            if((uint)selection>=R171Event.WeatherCount)return;
            Init();
            var race=R164Race.Current;
            if(selection!=mode){
                mode=selection;
                if(!race||!race.Started||!save)Preset();
                if(race)race.WeatherChanged();
            }
            if(save&&!R164Race.Isolated){
                PlayerPrefs.SetInt(Key,mode);
                PlayerPrefs.Save();
            }
        }
        // Stable forecast vs. elapsed race time, independent of time spent browsing cars.
        static float Forecast(float seconds){
            float t=Mathf.Repeat(seconds,164);
            if(t>=131||t<=8)return 0; // exact dry tail, no residual draw calls
            return .35f*Ramp(8,25,t)+.65f*Ramp(39,65,t)-.65f*Ramp(86,107,t)-.35f*Ramp(115,131,t);
        }
        static float Ramp(float lo,float hi,float x){
            float t=Mathf.Clamp01((x-lo)/(hi-lo));return t*t*(3-2*t);
        }
        static float Exposure(int stage,Vector3 p){
            // Submerged glass tube and high-altitude night finale stay sheltered.
            if(stage>=6)return 0;
            // Stage 5 begins on the exposed approach ~540 m before the
            // glass. Both forks share the canopy mouth in R146Motor.
            if(stage==5||p.x< -4500)return 1-Ramp(4565,4599,-p.x);
            return 1-Ramp(.04f,.59f,R146Motor.Enclosure(p));
        }
        static void Publish(float exposure){
            Rain=storm*exposure;
            Wet=film*exposure;
            Puddle=Wet*Wet;
        }
        internal static void Tick(Vector3 p){
            Init();
            var race=R164Race.Current;
            float target=mode==1?.35f:(mode==2||mode==R171Event.Night)?1:mode==3?Forecast(race?race.Elapsed:0):0;
            float dt=AudioListener.pause?0:Mathf.Min(.12f,Time.deltaTime);
            storm=Mathf.MoveTowards(storm,target,dt*.29f);
            film=Mathf.MoveTowards(film,storm,dt*(storm>film?.045f:.017f));
            Publish(film+storm<=0?0:Exposure(R164Course.PlayerStage,p));
        }
        // Identical world-space field to the track shader. No textures or raycasts.
        static float Pool(Vector3 p){
            return Ramp(.52f,.90f,.50f+.21f*Mathf.Sin(p.x*.75f+p.z*.24f)+
                .21f*Mathf.Sin(p.z*.93f-p.x*.16f)+.08f*Mathf.Sin(2.21f*p.x+1.26f*p.z));
        }
        public static float WaterAt(Vector3 pos)=>Puddle>0?Puddle*Pool(pos):0;
        internal static void ResetWheel(int i){side[i]=forward[i]=1;spray[i]=0;R171ABS.ClearFilm(i);}
        internal static void Contact(int i,int slot,Vector3 point,float speed,float load,bool soft,float dt){
            if(Wet<=0){ResetWheel(i);return;}
            float water=WaterAt(point),pump=evacuation[slot]*(i>=2?.965f:1);
            float v=Ramp(0,4,speed);
            float lift=Ramp(13,49,speed/pump)*water*Mathf.Clamp(1.18f-.18f*load,.75f,1.16f);
            float damp=Wet*v/pump;
            float lateral=1-Mathf.Min(soft?.265f:.37f,.173f*damp+.178f*lift);
            float longitudinal=1-Mathf.Min(soft?.33f:.43f,.225f*damp+.19f*lift);
            // NEW R14.31. Ordinary wet grip above, then partial flotation
            // only when a loaded tyre cannot evacuate a deep local pool.
            float skim=R171ABS.Film(i,speed,pump,water,load,dt);
            lateral*=1-(soft?.114f:.225f)*skim;
            longitudinal*=1-(soft?.094f:.184f)*skim;
            // A tyre takes a finite time to displace the film and regain contact.
            float k=Mathf.Clamp01(dt*(soft?9:15));
            side[i]+=k*(lateral-side[i]);forward[i]+=k*(longitudinal-forward[i]);
            spray[i]=Mathf.Clamp01((.60f*Wet+.47f*water+.18f*skim)*Ramp(1,35,speed)*pump*Ramp(0,.42f,load));
        }
        internal static bool HasFilm=>film>0;
        internal static float Risk(int stage,Vector3 p,Vector3 ahead,float speed){
            if(film<=0||stage>=6)return 0;
            float wet=film*Exposure(stage,p);
            if(wet<=0)return 0;
            AiChecks++;
            return Mathf.Clamp01(.78f*wet+.22f*wet*wet*Pool(ahead)*Ramp(10,30,speed));
        }
    }
}
