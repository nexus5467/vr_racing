using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using Driver=VRRacing.Desktop.R199Profiles;
using Career=VRRacing.Desktop.R198Campaign;
using Cup=VRRacing.Desktop.R199Season;
using History=VRRacing.Desktop.R198History;

namespace VRRacing.Desktop
{
    // NEW R14.61. Each profile owns its purse, garage, paid tiers and race receipts.
    // Rendering and vehicle physics only read the committed, in-memory snapshot.
    internal static partial class R201Bank
    {
        const int Starter=5000, Cars=12, Parts=3, Tiers=3;
        const int MaxBalance=1000000000;
        internal const string FileName="garage201.json";
        static readonly int[] prices={0,6400,14800,32000,5200,3600,9800,20800,23800,2800,11300,15900};
        static readonly int[] parts={550,400,450};
        [Serializable] sealed class Account
        {
            public int version,owned,gifts,balance,earned,paidLevel,chapters,seasons;
            // NEW R14.62. Default zero fields migrate existing wallets without changing any receipts.
            public bool champion;
            public int honours,streak,bestStreak,stampDay,stamps,medal,winner;
            public float bestFinal;
            public string end;
            public int[] tiers,fit;
            public string[] paid;
            public Account Duplicate(){
                var x=(Account)MemberwiseClone();
                x.tiers=(int[])tiers.Clone();x.fit=(int[])fit.Clone();
                // The transaction log is immutable. Only a race appends a new array.
                return x;
            }
            public bool Valid(){
                if(version!=1||end!="garage"||(uint)balance>MaxBalance||(uint)earned>MaxBalance||
                   (uint)owned>=(1<<Cars)||(gifts&1)==0||(owned&gifts)!=gifts||
                   paidLevel<1||paidLevel>Career.MaxLevel||(uint)chapters>2999997||(uint)seasons>999999||
                   seasons>chapters/3||tiers==null||fit==null||tiers.Length!=Cars*Parts||
                   fit.Length!=tiers.Length||paid==null||paid.Length>100000)return false;
                if((uint)honours>=1<<Cars||(uint)bestStreak>100000||(uint)streak>bestStreak||
                   (uint)stampDay>3652058||(uint)stamps>stampDay||(uint)medal>3||
                   (uint)winner>=Cars||!(bestFinal>=0&&bestFinal<float.PositiveInfinity)||
                   (medal>0&&(!champion||bestFinal<=0||(owned&(1<<3))==0)))return false;
                long expected=Starter+(long)earned;
                for(int slot=0;slot<Cars;slot++){
                    bool has=(owned&(1<<slot))!=0;
                    if(has&&(gifts&(1<<slot))==0)expected-=Price(slot);
                    for(int p=0;p<Parts;p++){
                        int k=slot*Parts+p;
                        if((uint)tiers[k]>Tiers||(uint)fit[k]>tiers[k]||(!has&&tiers[k]!=0))return false;
                        for(int level=1;level<=tiers[k];level++)expected-=Cost(slot,p,level);
                    }
                }
                return expected==balance;
            }
        }
        static Account account,pending;
        static string file;
        static bool restored;
        static readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
        public static int Balance=>account?.balance??0;
        public static int Earned=>account?.earned??0;
        public static bool Failed{get;private set;}
        public static string Notice{get;private set;}="";
        public static int RaceBonus{get;private set;}
        public static int LevelBonus{get;private set;}
        public static int ChapterBonus{get;private set;}
        public static int SeasonBonus{get;private set;}
        public static int Last=>RaceBonus+LevelBonus+ChapterBonus+SeasonBonus;
        public static string Receipt{
            get{
                if(pending!=null)return "奖金待保存，请检查磁盘";
                if(Last==0)return "";
                string s="+"+Last+" CR   ";
                if(RaceBonus>0)s+="赛事 "+RaceBonus;
                if(LevelBonus>0)s+=" · 等级 "+LevelBonus;
                if(ChapterBonus>0)s+=" · 章节 "+ChapterBonus;
                if(SeasonBonus>0)s+=" · 赛季 "+SeasonBonus;
                return s;
            }
        }
        public static int Count{
            get{int n=0;for(int i=0;i<Cars;i++)if(Owned(i))n++;return n;}
        }
        public static int Price(int slot)=>(uint)slot<Cars?prices[slot]:0;
        public static bool Owned(int slot)=>(uint)slot<Cars&&((account?.owned??1)&(1<<slot))!=0;
        public static int Tier(int slot,int part)=>account!=null&&Owned(slot)&&(uint)part<Parts?account.tiers[slot*Parts+part]:0;
        public static int Equipped(int slot,int part)=>account!=null&&Owned(slot)&&(uint)part<Parts?account.fit[slot*Parts+part]:0;
        public static int Cost(int slot,int part,int level){
            if((uint)slot>=Cars||(uint)part>=Parts||level<1||level>Tiers)return 0;
            return level*(parts[part]+120*(Career.UnlockLevel(slot)-1));
        }
        public static int LevelReward(int level)=>level>=2&&level<=Career.MaxLevel?1000*level:0;
        public static int ChapterReward(int chapter)=>chapter>=1&&chapter<=3?1000*(chapter+1):0;
        public static int SeasonReward(int rank)=>rank<1||rank>8?0:rank==1?10000:rank<=3?6000:3000;
        public static void Begin(){
            RaceBonus=LevelBonus=ChapterBonus=SeasonBonus=0;
            R202Finale.FinishedNow=false;
        }
        internal static void Reset(){
            R202Finale.Engaged=false;
            account=pending=null;file=null;Failed=restored=false;Notice="";Begin();
        }
        static Account Read(string path){
            try{
                Driver.Guard(path);
                if(!File.Exists(path)||new FileInfo(path).Length>4194304)return null;
                var a=JsonUtility.FromJson<Account>(File.ReadAllText(path,utf8));
                if(a==null||!a.Valid())return null;
                var ids=new HashSet<string>(StringComparer.Ordinal);
                foreach(var id in a.paid)if(!Guid.TryParseExact(id,"N",out _)||!ids.Add(id))return null;
                return a;
            }catch(Exception){return null;}
        }
        static bool Error(string text){Notice=text;return false;}
        static bool Fault(string text){Failed=true;return Error(text);}
        static bool Write(Account next){
            string root=Driver.Root;
            if(string.IsNullOrEmpty(root)||file!=Path.Combine(root,FileName)||!next.Valid())
                return Fault("车库未能保存，请检查车手档案");
            try{
                string bak=file+".bak";
                Driver.Guard(file);Driver.Guard(bak);
                Directory.CreateDirectory(root);
                string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    var bytes=utf8.GetBytes(JsonUtility.ToJson(next));
                    using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        stream.Write(bytes,0,bytes.Length);stream.Flush(true);
                    }
                    // Keep a known good backup if the damaged primary was bypassed.
                    if(File.Exists(file))File.Replace(tmp,file,restored?null:bak);
                    else File.Move(tmp,file);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
                account=next;pending=null;restored=Failed=false;
                try{if(!File.Exists(bak))File.Copy(file,bak);}
                catch(Exception e){Debug.LogWarning("R201 garage backup "+e.GetType().Name);}
                return true;
            }catch(Exception e){
                Debug.LogWarning("R201 garage save "+e.GetType().Name);
                return Fault("车库未能保存，请检查磁盘");
            }
        }
        internal static bool Flush()=>pending==null||Write(pending);
        static bool Migrating(string root){
            foreach(var name in new[]{"career-v1.json","progress-v1.json","progress-v2.json","season199.json","resume199.json"}){
                var source=Path.Combine(root,name);
                if(File.Exists(source)||File.Exists(source+".bak"))return true;
            }
            return false;
        }
        public static void Load(){
            R202Finale.Engaged=false;
            var root=Driver.Root;
            if(string.IsNullOrEmpty(root)){Reset();Fault("车手档案不可用");return;}
            string path=Path.Combine(root,FileName);
            if(path==file&&account!=null){if(Flush())RememberTitle202();return;}
            Reset();file=path;
            account=Read(file);
            if(account==null){account=Read(file+".bak");restored=account!=null;}
            if(account==null){
                if(File.Exists(file)||File.Exists(file+".bak")){Fault("车库文件损坏，请恢复车手备份");return;}
                int mask=1;
                if(Migrating(root)){
                    for(int slot=1;slot<Cars;slot++)
                        if(Career.UnlockLevel(slot)<=Career.Level)mask|=1<<slot;
                }
                var a=new Account{version=1,end="garage",balance=Starter,owned=mask,gifts=mask,
                    paidLevel=Career.Level,chapters=(Cup.Number-1)*3+Cup.Done/2,
                    seasons=Cup.Number-1+(Cup.Complete?1:0),
                    tiers=new int[Cars*Parts],fit=new int[Cars*Parts],paid=Array.Empty<string>()};
                if(!Write(a))return;
            }else{
                // The independent career or championship write may have reached
                // disk just before process exit. Replay only uncredited milestones.
                if(!R196Career.Failed)LevelUp();
                if(!Cup.Damaged)Milestones();
                if(restored&&pending==null)Write(account);
            }
            RememberTitle202();
        }
        static bool Ready(){
            if(account==null)return Error("车库不可用，请恢复车手备份");
            return Flush();
        }
        public static bool Buy(int slot){
            if(!Ready())return false;
            if((uint)slot>=Cars)return Error("无效车型");
            if(Owned(slot))return Error("已拥有这辆车");
            if(Career.Level<Career.UnlockLevel(slot))return Error("需要生涯 Lv. "+Career.UnlockLevel(slot));
            int price=Price(slot);
            if(Balance<price)return Error("还需 "+(price-Balance)+" CR");
            var next=account.Duplicate();
            next.balance-=price;next.owned|=1<<slot;
            if(!Write(next))return false;
            Notice="已加入车库    −"+price+" CR";return true;
        }
        public static bool Equip(int slot,int part,int level){
            if(!Ready())return false;
            if(!Owned(slot))return Error("请先购买该车");
            if((uint)part>=Parts||(uint)level>Tiers)return Error("无效的改装等级");
            int tier=Tier(slot,part),key=slot*Parts+part;
            if(level>tier+1)return Error("请依次购买升级");
            if(level==Equipped(slot,part))return Error("当前已装配");
            int price=level>tier?Cost(slot,part,level):0;
            if(Balance<price)return Error("还需 "+(price-Balance)+" CR");
            var next=account.Duplicate();
            next.balance-=price;
            next.tiers[key]=Math.Max(level,tier);next.fit[key]=level;
            if(!Write(next))return false;
            Notice=price>0?"已升级并装配    −"+price+" CR":level==0?"已恢复原厂部件":"已免费切换部件";
            return true;
        }
        static void Credit(Account next,int race,int level,int chapter,int season){
            int payout=race+level+chapter+season;
            if(payout<=0)return;
            if(next.balance>MaxBalance-payout||next.earned>MaxBalance-payout){Fault("奖金总额已达上限");return;}
            next.balance+=payout;next.earned+=payout;
            RaceBonus+=race;LevelBonus+=level;ChapterBonus+=chapter;SeasonBonus+=season;
            // Keep failed awards staged for a retry before any spend or slot change.
            // Purchase failures, in contrast, never enter this queue.
            pending=next;Write(next);
        }
        public static int RaceReward(History.Entry row){
            if(row==null||row.outcome!=History.Outcome.Finish||row.recovered||row.outOfTime||
               !(row.seconds>0&&row.seconds<float.PositiveInfinity)||row.course< -2||row.course> -1||
               (uint)row.mode>=3||(uint)row.kind>4||(uint)row.car>=Cars||(uint)row.level>2||
               (uint)row.weather>4||row.course==-1&&row.kind!=0)return 0;
            if(row.mode==0&&(row.position<1||row.position>row.field))return 0;
            // NEW RC1. The first cut earns only the participation amount.
            // Pay for each previous gate survived. No stacked placement bonuses.
            if(row.outOfRace)return row.kind==2?180+60*Math.Max(0,Math.Min(5,row.field-row.position)):0;
            int award=row.course==-1?4000:row.kind==1?(row.laps==2?900:1300):1400;
            if(row.mode==0){
                award+=row.position==1?1000:row.position==2?600:row.position==3?300:0;
                if(row.kind==3&&row.wonChase)award+=500;
            }
            if(row.mode==0||row.kind==4)award+=row.level==2?600:row.level==1?250:0;
            if(row.weather!=0)award+=row.weather==1?150:300;
            return award+(row.career?400:0);
        }
        // The validated history row survives a suspension with its original ID.
        // A restart that really completes a new race gets a fresh ID.
        public static void Settle(History.Entry row){
            var state=pending??account;
            int prize=RaceReward(row);
            if(state==null||prize<=0||!Guid.TryParseExact(row.id,"N",out _)||
               row.career&&(!Owned(row.car)||(Career.Level<Career.UnlockLevel(row.car)&&!(row.car==3&&state.medal>0)))||
               Array.IndexOf(state.paid,row.id)>=0)return;
            if(state.paid.Length>=100000){Fault("车手记录已满");return;}
            var next=state.Duplicate();
            Array.Resize(ref next.paid,next.paid.Length+1);
            next.paid[next.paid.Length-1]=row.id;
            bool improved=Classify202(next,row);
            Credit(next,prize,0,0,0);
            if(improved&&account==next){
                R202Finale.FinishedNow=true;
                ProtectMedal202();
            }
        }
        public static void LevelUp(){
            var state=pending??account;
            int level=Career.Level;
            if(state==null||level<=state.paidLevel||R196Career.Failed)return;
            var next=state.Duplicate();
            int amount=0;
            while(next.paidLevel<level)amount+=LevelReward(++next.paidLevel);
            Credit(next,0,amount,0,0);
        }
        public static void Series(){
            if(Cup.Counted&&!Cup.Failed&&!Cup.Invalid){Milestones();RememberTitle202();}
        }
        static void Milestones(){
            var state=pending??account;
            if(state==null||Cup.Damaged)return;
            int completed=(Cup.Number-1)*3+Cup.Done/2;
            if(completed<=state.chapters&&(!Cup.Complete||Cup.Number<=state.seasons))return;
            var next=state.Duplicate();
            int chapter=0,season=0;
            // Never replay whole past seasons from an old or mismatched file.
            next.chapters=Math.Max(next.chapters,(Cup.Number-1)*3);
            while(next.chapters<completed)chapter+=ChapterReward(next.chapters++%3+1);
            if(Cup.Complete&&Cup.Number>state.seasons){
                season=SeasonReward(Cup.Rank(0));
                next.seasons=Cup.Number;
            }
            Credit(next,0,0,chapter,season);
        }
    }
}
