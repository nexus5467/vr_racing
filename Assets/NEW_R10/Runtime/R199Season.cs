using System;
using System.IO;
using System.Text;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.59. Every round uses the same eight driver identities, even after
    // switching cars. Driver 0 is the profile owner. AI id n maps to column n+1.
    internal static class R199Season
    {
        internal const int Rounds=6,Seats=8,Dnf=9;
        static readonly int[] scores={0,25,18,15,12,10,8,6,4,0};
        static readonly int[] weather={0,1,2,4,3,0};
        static readonly int[] levels={0,0,1,1,2,2};
        static readonly int[] contact={0,1,1,1,1,2};
        static readonly string[] chapters={"初出港湾","穿越风雨","巅峰对决"};
        static readonly string[] stages={"港湾揭幕战","细雨追逐","暴雨突围","霓虹之夜","风云变幻","浮岛决赛"};
        internal static string Chapter(int round)=>chapters[round/2];
        internal static string Event(int round)=>stages[round];
        internal static int Weather(int round)=>weather[round];
        internal static int Difficulty(int round)=>levels[round];
        internal static int Contact(int round)=>contact[round];
        internal static int Award(int place)=>(uint)place<=Dnf?scores[place]:0;
        internal static string Driver(int index)=>index==0?R199Profiles.Name:R198Drivers.Name(index-1);

        // Never trust derived standings from disk. Validate each row as a set
        // of consecutive podium places followed by optional non-finishers.
        [Serializable] sealed class Sheet
        {
            public int version,season,done,titles,previousChampion;
            public string uid,end;
            public int[] places,cars;
            public float[] seconds;
            public static Sheet Start(int season,int titles,int previous){
                return new Sheet{version=1,season=season,titles=titles,uid=Guid.NewGuid().ToString("N"),
                    end="finish",previousChampion=previous,places=new int[Seats*Rounds],
                    cars=new int[Rounds],seconds=new float[Rounds]};
            }
            public Sheet Duplicate(){
                var copy=(Sheet)MemberwiseClone();
                copy.places=(int[])places.Clone();copy.cars=(int[])cars.Clone();
                copy.seconds=(float[])seconds.Clone();return copy;
            }
            public int Place(int round,int seat)=>places[round*Seats+seat];
            public int Points(int seat){
                int total=0;
                for(int n=0;n<done;n++)total+=Award(Place(n,seat));
                return total;
            }
            public int Finishes(int seat,int position){
                int count=0;
                for(int n=0;n<done;n++)if(Place(n,seat)==position)count++;
                return count;
            }
            // Count back wins, seconds, etc. If tied on the entire distribution,
            // the better result in the most recent differing round wins.
            public int Compare(int a,int b){
                int diff=Points(b)-Points(a);
                for(int p=1;p<=Seats&&diff==0;p++)diff=Finishes(b,p)-Finishes(a,p);
                for(int i=done-1;i>=0&&diff==0;i--)diff=Place(i,a)-Place(i,b);
                return diff!=0?diff:a-b;
            }
            public bool Sane(){
                if(version!=1||end!="finish"||!Guid.TryParseExact(uid,"N",out _)||
                    season<1||season>999999||titles<0||titles>season-1+(done==Rounds?1:0)||
                    (season==1?previousChampion!=-1:(uint)previousChampion>=Seats)||
                    (uint)done>Rounds||places==null||places.Length!=Rounds*Seats||
                    cars==null||cars.Length!=Rounds||seconds==null||seconds.Length!=Rounds)return false;
                for(int n=0;n<Rounds;n++){
                    if(n<done){
                        if((uint)cars[n]>=12||!(seconds[n]>0&&seconds[n]<float.PositiveInfinity))return false;
                    }else if(cars[n]!=0||seconds[n]!=0)return false;
                    int mask=0,count=0;
                    for(int j=0;j<Seats;j++){
                        int p=Place(n,j);
                        if(n>=done){if(p!=0)return false;continue;}
                        if(p==Dnf&&j!=0)continue;
                        if(p<1||p>Seats||(mask&(1<<p))!=0)return false;
                        count++;mask|=1<<p;
                    }
                    if(mask!=(1<<(count+1))-2)return false;
                }
                return true;
            }
        }

        static Sheet sheet;
        static string path,ticket;
        static int current;
        static R164Race owner;
        static float deadline;
        static bool loaded,damaged,queue;
        internal static bool Active=>ticket!=null;
        internal static bool Complete=>Done==Rounds;
        internal static int Done=>sheet?.done??0;
        internal static int Number=>sheet?.season??1;
        internal static int Titles=>sheet?.titles??0;
        internal static int PreviousChampion=>sheet?.previousChampion??-1;
        internal static bool Damaged=>damaged;
        internal static bool Restored{get;private set;}
        internal static bool Counted{get;private set;}
        internal static bool Invalid{get;private set;}
        internal static bool Failed{get;private set;}
        internal static string Title=>"第 "+(current+1)+" 站    "+Event(current);
        internal static int Round=>current;
        internal static int Remaining=>Math.Max(0,(int)Math.Ceiling(deadline-Time.time));
        internal static string Token=>Active&&!Counted&&!Invalid?ticket:"";
        internal static int Points(int seat)=>sheet.Points(seat);
        internal static int Place(int n,int seat)=>sheet.Place(n,seat);
        internal static int Wins(int seat)=>sheet.Finishes(seat,1);
        internal static float Seconds(int n)=>sheet.seconds[n];
        internal static int Car(int n)=>sheet.cars[n];
        internal static int Rank(int seat){
            int rank=1;
            for(int i=0;i<Seats;i++)if(sheet.Compare(i,seat)<0)rank++;
            return rank;
        }
        internal static int[] Order(){
            int[] order=new int[Seats];
            for(int i=0;i<Seats;i++)order[Rank(i)-1]=i;
            return order;
        }
        internal static int Champion=>Complete?Order()[0]:-1;
        static string NextTicket=>sheet.uid+"-"+sheet.done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset(){
            loaded=damaged=Restored=queue=false;sheet=null;path=null;Detach();
        }
        static void Detach(){
            owner=null;ticket=null;current=0;deadline=0;
            Invalid=Failed=Counted=false;
        }
        static Sheet Read(string file){
            try{
                if(!File.Exists(file)||new FileInfo(file).Length>16384)return null;
                var value=JsonUtility.FromJson<Sheet>(File.ReadAllText(file,Encoding.UTF8));
                return value!=null&&value.Sane()?value:null;
            }catch(Exception){return null;}
        }
        static string FileName(){
            string folder=R199Profiles.Root;
            return string.IsNullOrEmpty(folder)?null:Path.Combine(folder,"season199.json");
        }
        internal static void Load(){
            string source=FileName();
            if(loaded&&source==path)return;
            Reset();loaded=true;path=source;
            if(path!=null){
                sheet=Read(path);
                if(sheet==null){sheet=Read(path+".bak");Restored=sheet!=null;}
                damaged=sheet==null&&(File.Exists(path)||File.Exists(path+".bak"));
            }
            if(sheet==null)sheet=Sheet.Start(1,0,-1);
        }
        static bool Commit(Sheet value){
            // A failed write must not advance the race cursor or grant a title.
            if(path==null||damaged||path!=FileName()||!value.Sane())return false;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp=path+".tmp",bak=path+".bak";
                File.WriteAllText(tmp,JsonUtility.ToJson(value),new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(tmp,path,Restored?null:bak);
                else File.Move(tmp,path);
                sheet=value;Restored=false;
                if(!File.Exists(bak)){
                    try{File.Copy(path,bak);}catch(Exception e){Debug.LogWarning("R199 season backup "+e.GetType().Name);}
                }
                return true;
            }catch(Exception e){Debug.LogWarning("R199 season save "+e.GetType().Name);return false;}
        }
        internal static void Hall(){Detach();Load();}
        internal static void Cancel(){Detach();R198Campaign.Active=false;queue=false;}
        internal static void QueueNext(){queue=true;}
        internal static bool TakeNext(){
            bool take=queue;queue=false;return take;
        }
        internal static bool NewSeason(){
            if(!Complete||Active||Number>=999999)return false;
            return Commit(Sheet.Start(Number+1,Titles,Champion));
        }
        internal static bool Enter(){
            Load();
            if(Complete||damaged||path==null)return false;
            if((Restored||!File.Exists(path))&&!Commit(sheet))return false;
            Activate();
            if(!R198Campaign.Allowed(S.Car))S.Car=0;
            return true;
        }
        static void Activate(){
            Detach();current=Done;ticket=NextTicket;
            S.EndPractice();R198Campaign.Active=true;
            S.Mode=0;S.Field=Seats;S.Weather=weather[current];
            S.Difficulty=levels[current];S.Contact=contact[current];
        }
        // Previewing a saved checkpoint must not activate a season, mutate
        // grid settings or rewind a championship that already progressed.
        internal static bool ValidTicket(string token){
            Load();
            return !string.IsNullOrEmpty(token)&&!Complete&&!damaged&&path!=null&&token==NextTicket;
        }
        internal static bool Restore(string token){
            if(!ValidTicket(token)||S.Mode!=0||S.Field!=Seats||S.Weather!=weather[Done]||
                S.Difficulty!=levels[Done]||S.Contact!=contact[Done]||
                R198Campaign.UnlockLevel(S.Car)>R198Campaign.Level)return false;
            Activate();return true;
        }
        internal static void Bind(R164Race race){
            if(!Active)return;
            if(Counted||ticket!=NextTicket||owner==race)return;
            owner=race;Invalid=Failed=false;deadline=0;
        }
        internal static bool Tick(R164Race race,bool retry=false){
            if(!race||!Active||race!=owner||!race.Finished||Counted||Invalid||(Failed&&!retry))return false;
            if(current!=Done||ticket!=NextTicket||!R198Campaign.Active||!R198Campaign.Allowed(race.Slot)||
                race.EventMode!=0||race.Practising||S.Recovered||race.CompletedStages!=7||
                R164Race.FieldSize!=Seats||R164Race.Difficulty!=levels[current]||
                R164Race.ContactLevel!=contact[current]||R170Weather.Mode!=weather[current]){
                Invalid=true;return true;
            }
            // Award actual finishes only. A trailing car cannot hold up the player
            // indefinitely if its vehicle failed to make it to the last island.
            if(deadline==0)deadline=Time.time+45;
            if(race.Finishers<Seats&&Time.time<deadline)return false;
            int[] row=new int[Seats];
            for(int i=1;i<=Seats;i++){
                int index=race.StandingDriver(i)+1;
                if((uint)index>=Seats||row[index]!=0){Invalid=true;return true;}
                row[index]=race.StandingTime(i)<0?Dnf:i;
            }
            if(row[0]!=race.Position){Invalid=true;return true;}
            var candidate=sheet.Duplicate();
            Array.Copy(row,0,candidate.places,current*Seats,Seats);
            candidate.cars[current]=race.Slot;candidate.seconds[current]=race.Elapsed;
            candidate.done++;
            if(candidate.done==Rounds){
                bool champion=true;
                for(int i=1;i<Seats;i++)if(candidate.Compare(i,0)<0)champion=false;
                if(champion)candidate.titles++;
            }
            if(!candidate.Sane()){Invalid=true;return true;}
            Counted=Commit(candidate);Failed=!Counted;
            if(S.Testing)Debug.Log($"R199 SEASON season={Number} round={current+1} rank={row[0]} score={Points(0)} done={Done} saved={Counted} champion={Champion} cups={Titles}");
            return true;
        }
    }
}
