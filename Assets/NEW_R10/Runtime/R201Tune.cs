using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.61. Player equipment only. Numbers are gameplay deltas in tenths
    // of a percent at level 3. Each level replaces, never multiplies, the last.
    internal static class R201Tune
    {
        readonly struct Package {
            public readonly string engine,brakes,tyres;
            public readonly int power,brake,grip;
            public Package(string e,string b,string t,int p,int stop,int road){
                engine=e;brakes=b;tyres=t;power=p;brake=stop;grip=road;
            }
            public int Gain(int part)=>part==0?power:part==1?brake:grip;
        }
        // Same selection order as R195Cars and R165Balance. For example, the
        // EV has strong launch torque already, and the 4x4 favours braking.
        static readonly Package[] kits={
            new Package("十二缸进气","碳陶制动","高速公路胎", 72,61,38), // 812
            new Package("八缸凸轮","四活塞制动","宽肩街胎", 87,68,43), // Fastback
            new Package("双电机逆变器","复合制动","低阻运动胎", 60,75,46), // EV
            new Package("增压冷却","轻量碳陶盘","高速热熔胎", 56,53,34), // Hypercar
            new Package("小涡轮调校","通风盘","轻量运动胎", 103,78,53), // Pocket
            new Package("拉力增压","耐热刹车片","拉力公路胎", 98,74,51), // Rally
            new Package("水平六缸进气","钻孔盘","巡航运动胎", 81,65,41), // Targa
            new Package("赛道歧管","浮动制动盘","赛道半热熔", 73,58,48), // Track
            new Package("宽体六缸排气","双片制动盘","宽体漂移胎", 94,60,36), // Widebody
            new Package("等长排气","轻量卡钳","轻量漂移胎", 85,71,39), // PG86
            new Package("双涡轮标定","六活塞制动","街道半热熔", 90,66,45), // S34
            new Package("四驱进气","重载通风盘","全路况公路胎", 78,82,50) // GMS
        };
        static int Units(int cap,int level){
            switch(level){
                case 1:return (cap*40+50)/100;
                case 2:return (cap*73+50)/100;
                case 3:return cap;
                default:return 0;
            }
        }
        static readonly string[,,] labels=Labels();
        static string[,,] Labels(){
            var all=new string[kits.Length,3,4];
            for(int s=0;s<kits.Length;s++)for(int p=0;p<3;p++){
                string spec=p==0?"轮端扭矩":p==1?"制动力矩":"轮胎抓地";
                all[s,p,0]="原厂";
                for(int k=1;k<=3;k++){
                    int u=Units(kits[s].Gain(p),k);
                    all[s,p,k]=spec+" +"+(u/10)+"."+(u%10)+"%";
                }
            }
            return all;
        }
        public static string Name(int slot,int part){
            if((uint)slot>=kits.Length||(uint)part>=3)return "";
            var p=kits[slot];
            return part==0?p.engine:part==1?p.brakes:p.tyres;
        }
        public static string Effect(int slot,int part,int level)=>
            (uint)slot<kits.Length&&(uint)part<3&&(uint)level<4?labels[slot,part,level]:"";

        // Segment and solo sand challenges use practice mode (3), not the
        // time-trial mode (1). Keep their old ghost files directly comparable.
        public static bool StockOnly=>R195Session.Mode==1||R200Event.Timed||
            (R196Practice.Active&&!R199SandRace.Racing);
        internal readonly struct Kit {
            public readonly float Power,Brake,Grip;
            public Kit(int p,int b,int t){Power=1+p*.001f;Brake=1+b*.001f;Grip=1+t*.001f;}
            // Only soften the extra launch thrust. No speed clamp, head motion
            // or camera effects. Full road-speed benefits remain identical.
            internal float Drive(float kmh,bool soft){
                float ramp=Mathf.InverseLerp(5,55,kmh);
                return Mathf.Lerp(1f,Power,Mathf.Lerp(soft?.35f:.60f,1f,ramp*ramp*(3f-2f*ramp)));
            }
            internal float Service(float speed,bool soft){
                return Mathf.Lerp(1f,Brake,Mathf.InverseLerp(1f,soft?15f:10f,speed));
            }
            internal float Contact(float speed,float waterFilm){
                return Mathf.Lerp(1f,Grip,Mathf.InverseLerp(3f,9f,speed)*(1f-Mathf.Clamp01(waterFilm)));
            }
        }
        static readonly Kit stock=new Kit(0,0,0);
        internal static Kit Resolve(int slot){
            if((uint)slot>=kits.Length||StockOnly)return stock;
            var p=kits[slot];
            return new Kit(Units(p.power,R201Bank.Equipped(slot,0)),Units(p.brake,R201Bank.Equipped(slot,1)),
                           Units(p.grip,R201Bank.Equipped(slot,2)));
        }
    }
}
