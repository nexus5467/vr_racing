using System;
using System.IO;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.57. The R164Race record bank is authoritative. Take its snapshot
    // before the finish updates it, and keep the preceding valid run separately.
    internal static class R197Times
    {
        [Serializable] sealed class History {
            public int format=1;
            public string key;
            public float[] times;
        }
        static readonly float[] before=new float[8];
        static R164Race owner;
        static History last;
        static string file,identity;
        static bool settled,recovered;
        internal static bool WriteFailed {get;private set;}
        internal static float Old(int index)=>(uint)index<8?before[index]:-1;
        internal static float Last(int index)=>last!=null&&(uint)index<8?last.times[index]:-1;
        internal static bool Timed(R164Race race)=>race&&race.EventMode<=1&&!race.Practising&&!S.Recovered;
        static string Key(R164Race r){
            var key=r.EventMode+"_"+r.Slot+"_"+R170Weather.Mode;
            if(r.EventMode==0)key+="_"+R164Race.FieldSize+"_"+R164Race.Difficulty+"_"+R164Race.ContactLevel;
            return key;
        }
        static History Read(string path){
            try{
                if(!File.Exists(path)||new FileInfo(path).Length>2048)return null;
                var data=JsonUtility.FromJson<History>(File.ReadAllText(path));
                if(data==null||data.format!=1||data.key!=identity||data.times==null||data.times.Length!=8)return null;
                float sum=0;
                for(int i=0;i<8;i++){
                    if(!(data.times[i]>0&&data.times[i]<86400))return null;
                    if(i<7)sum+=data.times[i];
                }
                return Mathf.Abs(sum-data.times[7])<.05f?data:null;
            }catch(Exception){return null;}
        }
        internal static void Reload199(){
            owner=null;last=null;file=identity=null;settled=recovered=WriteFailed=false;
            for(int i=0;i<before.Length;i++)before[i]=-1;
        }
        internal static void Capture(R164Race race){
            if(!S.Enabled||!race||race.Started||race.EventMode>1||(uint)race.Slot>=12)return;
            string id=Key(race);
            if(owner==race&&id==identity)return;
            owner=race;identity=id;settled=WriteFailed=recovered=false;
            for(int i=0;i<8;i++)
                before[i]=R164Race.Lookup(race.EventMode,race.Slot,R170Weather.Mode,R164Race.FieldSize,
                    R164Race.Difficulty,R164Race.ContactLevel,i);
            last=null;file=null;
            string folder=R199Profiles.Root;
            if(string.IsNullOrEmpty(folder))return;
            file=Path.Combine(folder,"Splits","last_"+identity+".json");
            last=Read(file);
            if(last==null){last=Read(file+".bak");recovered=last!=null;}
        }
        internal static void Finish(R164Race race){
            if(settled||!Timed(race)||owner!=race||!S.Configured||!race.Finished||
               race.CompletedStages!=7||identity!=Key(race)||string.IsNullOrEmpty(file))return;
            settled=true;
            var data=new History{key=identity,times=new float[8]};
            for(int i=0;i<7;i++){
                data.times[i]=race.Split(i);
                if(!(data.times[i]>0))return;
            }
            data.times[7]=race.Elapsed;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file+".tmp",JsonUtility.ToJson(data));
                if(File.Exists(file))File.Replace(file+".tmp",file,recovered?null:file+".bak");
                else File.Move(file+".tmp",file);
                if(!File.Exists(file+".bak"))File.Copy(file,file+".bak");
            }catch(Exception ex){
                WriteFailed=true;
                Debug.LogWarning("R197 split history "+ex.GetType().Name);
            }
        }
        internal static string Difference(float seconds){
            var ms=Mathf.RoundToInt(seconds*1000);
            return ms==0?"持平":(ms<0?"快 ":"慢 ")+(Mathf.Abs(ms)*.001f).ToString("0.000")+" s";
        }
    }
}
