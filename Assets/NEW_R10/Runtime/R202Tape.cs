using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using P=VRRacing.Desktop.R196Practice;
using S=VRRacing.Desktop.R195Session;
using Grid=VRRacing.Desktop.R199SandRace;
using Profiles=VRRacing.Desktop.R199Profiles;

namespace VRRacing.Desktop
{
    // NEW R14.62. One complete run and one ticket-bound suspended run per driver.
    // The packet stream is independent of the PB/ghost recorder and world playback.
    [DisallowMultipleComponent,DefaultExecutionOrder(2095)]
    internal sealed class R202Tape : MonoBehaviour
    {
        const int Magic=0x52543232,Version=2,MaxBytes=8*1024*1024;
        const int Chunk=256,MaxFrames=30720,MaxMarks=96;
        const byte Hidden=255,Jump=128;
        const float Step=.05f;
        const string CompleteFile="race202.bin",PendingFile="pending202.bin";
        enum Moment : byte { Start,Pass,Drift,Flight,Hit,Finish,Cut,Timeout,Resume }
        static readonly string[] names={"发车","超车","漂移","飞跃","碰撞","冲线","淘汰","超时","续赛"};
        struct Key {
            public Vector3 pos;
            public Quaternion rot;
            public float metres;
            public byte flags;
        }
        struct Marker {
            public float time;
            public Moment type;
        }
        sealed class Block {
            internal readonly float[] times=new float[Chunk];
            internal readonly uint[] dash=new uint[Chunk];
            internal readonly Key[] keys;
            internal Block(int field){keys=new Key[Chunk*field];}
        }
        sealed class Run {
            internal readonly Block[] pages=new Block[MaxFrames/Chunk];
            internal readonly Marker[] marks=new Marker[MaxMarks];
            internal readonly int[] slots=new int[8];
            internal int field,mode,weather,course,kind,laps,size,events;
            internal float step=Step,offset;
            internal long ticket;
            internal float Length=>size>0?At(size-1):0;
            internal float At(int frame)=>pages[frame/Chunk].times[frame%Chunk];
            internal uint Dash(int frame)=>pages[frame/Chunk].dash[frame%Chunk];
            internal void PushDash(int frame,uint word){pages[frame/Chunk].dash[frame%Chunk]=word;}
            internal Key Get(int frame,int i)=>pages[frame/Chunk].keys[(frame%Chunk)*field+i];
            internal void Set(int frame,int i,Key k){pages[frame/Chunk].keys[(frame%Chunk)*field+i]=k;}
            internal void Allocate(int frame,float time){
                int page=frame/Chunk;
                if(pages[page]==null)pages[page]=new Block(field);
                pages[page].times[frame%Chunk]=time;
            }
            internal void Mark(float t,Moment type){
                // Leave space for the final result. Coalesce a drift chain or
                // contact sequence instead of filling the timeline with repeats.
                if(events>=MaxMarks-1&&type!=Moment.Finish&&type!=Moment.Cut&&type!=Moment.Timeout)return;
                if(events>=MaxMarks)return;
                for(int i=events-1;i>=0&&t-marks[i].time<2.25f;i--)
                    if(marks[i].type==type)return;
                marks[events++]=new Marker{type=type,time=t};
            }
            internal void Reduce(){
                // Very long drives halve the density, not the recorded timespan.
                for(int b=2;b<size;b+=2){
                    int d=b/2;
                    Allocate(d,At(b));PushDash(d,Dash(b));
                    for(int k=0;k<field;k++){
                        var key=Get(b,k);
                        byte prior=Get(b-1,k).flags;
                        if((prior&Jump)!=0)key.flags|=Jump;
                        Set(d,k,key);
                    }
                }
                size/=2;step*=2;
            }
            internal int Before(float t){
                int lo=0,hi=size;
                while(hi-lo>1){
                    int mid=(lo+hi)/2;
                    if(At(mid)<=t)lo=mid;else hi=mid;
                }
                return lo;
            }
            internal bool Sample(float t,int i,out Vector3 pos,out Quaternion rot,out int stage,out float m){
                pos=Vector3.zero;rot=Quaternion.identity;stage=0;m=0;
                if((uint)i>=field||size==0||!Finite(t))return false;
                t=Mathf.Clamp(t,0,Length);
                int lo=Before(t),hi=lo+1;
                var a=Get(lo,i);
                if(a.flags==Hidden)return false;
                stage=a.flags&7;pos=a.pos;rot=a.rot;m=a.metres;
                if(hi<size){
                    var b=Get(hi,i);
                    // Preserve the outgoing view until the actual transition.
                    if(b.flags==stage&&(b.pos-a.pos).sqrMagnitude<35*35&&Mathf.Abs(b.metres-m)<50){
                        float u=(t-At(lo))/(At(hi)-At(lo));
                        pos=Vector3.Lerp(a.pos,b.pos,u);
                        rot=Quaternion.Slerp(a.rot,b.rot,u);
                        m=Mathf.Lerp(m,b.metres,u);
                    }
                }
                return true;
            }
        }

        static R202Tape recorder;
        static Run recent;
        // When the fallback was the only readable copy, do not rotate a bad
        // primary over it on the next successful write for that driver.
        static string keepCompleteBackup,keepPendingBackup;
        R164Race owner;
        PlayerVehicleSwitcher roster;
        Rigidbody chassis;
        Run live;
        string folder;
        bool stopped,cut,partial;
        int passes,drifts,flights,hits,previousStage;
        float next;
        internal static bool Ready=>recent!=null&&recent.size>1;
        internal static bool ThisRace{get;private set;}
        internal static string Status{get;private set;}="尚无完赛回放";
        internal static int Count=>recent?.field??0;
        internal static int Frames=>recent?.size??0;
        internal static int Slot(int i)=>(uint)i<Count?recent.slots[i]:-1;
        internal static int Mode=>recent?.mode??0;
        internal static int Course=>recent?.course??-1;
        internal static bool Sand=>Course==-2;
        internal static int Kind=>recent?.kind??0;
        internal static int Laps=>recent?.laps??0;
        internal static int Weather=>recent?.weather??0;
        internal static float Duration=>recent?.Length??0;
        internal static int MarkCount=>recent?.events??0;
        internal static float MarkTime(int i)=>(uint)i<MarkCount?recent.marks[i].time:0;
        internal static string MarkName(int i)=>(uint)i<MarkCount?names[(int)recent.marks[i].type]:"";
        internal static string Label {
            get{
                if(!Ready)return Status;
                string title=Sand?R200Event.Name(Kind):Course>=0?R164Race.StageName(Course)+"练习":R195Event.ModeName(Mode);
                return title+"    "+Count+" 车    "+((int)Duration/60).ToString("00")+":"+((int)Duration%60).ToString("00");
            }
        }
        // V2 adds one word per timestamp, never per rival. Speed uses 14 bits
        // (1/16 km/h), normalized engine speed 13 bits and gear+1 five bits.
        static uint PackDash(float speed,float rev,int gear){
            uint v=(uint)(Mathf.Clamp(Finite(speed)?speed:0,0,1023.9375f)*16+.5f);
            uint rpm=(uint)(Mathf.Clamp(Finite(rev)?rev:0,0,1)*8191+.5f);
            return v|(rpm<<14)|((uint)(gear< -1?0:gear>30?31:gear+1)<<27);
        }
        internal static Vector4 Dials(float time){
            if(!Ready||!Finite(time))return default;
            float t=Mathf.Clamp(time,0,Duration);
            int lo=recent.Before(t),hi=lo+1;
            uint a=recent.Dash(lo),b=a;
            float u=0;
            if(hi<recent.size){
                var ka=recent.Get(lo,0);var kb=recent.Get(hi,0);
                if(kb.flags==(ka.flags&7)&&(kb.pos-ka.pos).sqrMagnitude<35*35&&Mathf.Abs(kb.metres-ka.metres)<50){
                    b=recent.Dash(hi);
                    u=(t-recent.At(lo))/(recent.At(hi)-recent.At(lo));
                }
            }
            return new Vector4(Mathf.Lerp(a&16383u,b&16383u,u)/16f,
                Mathf.Lerp((a>>14)&8191u,(b>>14)&8191u,u)/8191f,(int)(a>>27)-1,0);
        }
        internal static bool Pose(float time,int i,out Vector3 pos,out Quaternion rot,out int stage,out float metres){
            if(Ready)return recent.Sample(time,i,out pos,out rot,out stage,out metres);
            pos=Vector3.zero;rot=Quaternion.identity;stage=0;metres=0;return false;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTape(){
            recent=null;recorder=null;ThisRace=false;Status="尚无完赛回放";
        }
        internal static void Hall(){
            ResetTape();keepCompleteBackup=keepPendingBackup=null;
            string root=Profiles.Root;
            if(string.IsNullOrEmpty(root)){Status="车手档案不可用";return;}
            recent=Load(root,CompleteFile,0,out bool restored,out bool invalid);
            if(restored)keepCompleteBackup=root;
            if(Ready)Status=restored?"已载入备用回放":recent.offset>0?"仅保留续赛后片段":"最近一场";
            else if(invalid)Status="回放无法读取，请重新完赛";
        }
        internal static void Bind(R164Race race){
            if(!race||!S.Enabled||R202Replay.Pending||R202Replay.Active)return;
            if(recorder&&recorder.owner==race)return;
            ResetTape();
            if(!race.TryGetComponent<R202Tape>(out var host))host=race.gameObject.AddComponent<R202Tape>();
            host.owner=race;host.folder=Profiles.Root;
            host.live=null;host.stopped=false;host.cut=false;
            recorder=host;
        }
        void Start(){roster=FindObjectOfType<PlayerVehicleSwitcher>();}
        void OnDestroy(){if(recorder==this)recorder=null;}
        static int CurrentPasses(R164Race r)=>Grid.Racing?Grid.Passes:r.Passes;
        static int CurrentHits(){
            if(Grid.Racing)return Grid.PlayerHits+Grid.RivalHits;
            var g=R162Rivals.Current;
            return g?g.ContactCount+g.RivalHitCount:0;
        }
        static int CurrentFlights()=>R161Flight.Current?R161Flight.Current.Flights:0;
        static int CurrentDrifts(R164Race r)=>R168Drift.Current?R168Drift.Current.Entries:r.CleanDrifts;
        bool Done=>owner.Finished||(P.Active&&P.Completed);
        void Begin(){
            chassis=roster.CurrentCar.GetComponent<Rigidbody>();
            int course=R198Desert.Active?-2:P.Active?P.Stage:-1;
            int field=course==-2?Grid.Cars:owner.EventMode==0?R164Race.FieldSize:1;
            if(field!=1&&field!=4&&field!=6&&field!=8){stopped=true;return;}
            var x=R199Resume.Resumed?R199Resume.Data:null;
            if(x!=null&&!string.IsNullOrEmpty(folder)){
                var prior=Load(folder,PendingFile,x.utc,out bool recovered,out _);
                if(recovered)keepPendingBackup=folder;
                if(prior!=null&&prior.field==field&&prior.course==course&&prior.mode==owner.EventMode&&
                   prior.slots[0]==owner.Slot&&prior.kind==R200Event.Kind&&(prior.kind!=1||prior.laps==R200Event.Laps)&&
                   prior.weather==R170Weather.Mode&&Mathf.Abs(prior.offset+prior.Length-x.elapsed)<.03f){
                    live=prior;live.ticket=0;live.Mark(live.Length,Moment.Resume);cut=true;
                }
            }
            if(live==null){
                live=new Run{field=field,course=course,mode=owner.EventMode,kind=R200Event.Kind,
                             laps=R200Event.Laps,weather=R170Weather.Mode,offset=x?.elapsed??0};
                live.slots[0]=owner.Slot;
                for(int i=1;i<field;i++)live.slots[i]=R162Rivals.SlotFor(i-1);
                live.Mark(0,x==null?Moment.Start:Moment.Resume);
            }
            partial=live.offset>0;
            Status=partial?"记录续赛片段":"正在记录";
            next=live.Length;
            passes=CurrentPasses(owner);hits=CurrentHits();drifts=CurrentDrifts(owner);
            flights=CurrentFlights();previousStage=owner.Stage;
            if(S.Testing)Debug.Log($"R202 RECORD field={field} slot={owner.Slot} course={course} kind={live.kind} resume={x!=null} previous={live.size} offset={live.offset:F3}");
        }
        void Detect(float t){
            int p=CurrentPasses(owner),d=CurrentDrifts(owner),f=CurrentFlights(),h=CurrentHits();
            if(p>passes)live.Mark(t,Moment.Pass);
            if(d>drifts)live.Mark(t,Moment.Drift);
            if(f>flights)live.Mark(t,Moment.Flight);
            if(h>hits)live.Mark(t,Moment.Hit);
            passes=p;drifts=d;flights=f;hits=h;
        }
        void Capture(float t,bool force){
            if(live.size>0&&t<=live.Length)return;
            cut|=R164Course.Relocated||previousStage!=owner.Stage;
            if(!force&&!cut&&t+.00001f<next)return;
            if(live.size>=MaxFrames)live.Reduce();
            int j=live.size;
            live.Allocate(j,t);
            var car=roster.CurrentCar;
            var tr=car.transform;
            live.PushDash(j,PackDash(chassis?chassis.velocity.magnitude*3.6f:0,car.EngineRPM/Mathf.Max(1,car.MaxRPM),car.CurrentGear));
            var player=new Key{pos=tr.position,rot=tr.rotation,metres=owner.Progress,flags=(byte)(owner.Stage|(cut?Jump:0))};
            live.Set(j,0,player);
            var pack=R162Rivals.Current;
            for(int i=1;i<live.field;i++){
                int id=i-1;
                Key k=new Key{flags=Hidden};
                if(live.course==-2){
                    if(Grid.ReplayPose202(id,out k.pos,out k.rot,out k.metres))k.flags=1;
                }else if(pack&&pack.Running){
                    var root=pack.DriverRoot(id);
                    if(root){
                        k.pos=root.position;k.rot=root.rotation;k.metres=pack.CourseMetres(id);
                        k.flags=(byte)pack.Stage(id);
                    }
                }
                if(cut)k.flags|=Jump;
                live.Set(j,i,k);
            }
            live.size++;
            next=(Mathf.Floor(t/live.step+.0002f)+1)*live.step;
            previousStage=owner.Stage;cut=false;
        }
        void LateUpdate(){
            if(recorder!=this||stopped||!owner||!owner.Started||R202Replay.Pending||R202Replay.Active||R199Resume.Pending)return;
            if(!roster||!roster.CurrentCar||(uint)owner.Slot>=12||!R164Course.Ready)return;
            if(live==null)Begin();
            if(live==null)return;
            if(owner.Slot!=live.slots[0]||roster.CurrentIndex!=owner.Slot){
                stopped=true;Status="本局换车，未保存回放";return;
            }
            float t=Mathf.Max(0,owner.Elapsed-live.offset);
            if(live.size==0)Capture(0,true);
            Detect(t);Capture(t,Done);
            if(Done)Seal(t);
        }
        internal static void Finish(R164Race race){
            if(recorder&&recorder.owner==race&&!recorder.stopped&&race&&recorder.Done)
                recorder.LateUpdate();
        }
        internal static void Suspend(R164Race race,R199Resume.Save save){
            var active=recorder;
            if(!active||active.owner!=race||active.live==null||active.stopped||save==null)return;
            var run=active.live;
            active.Capture(save.elapsed-run.offset,true);
            run.ticket=save.utc;
            bool ok=Store(active.folder,PendingFile,run);
            run.ticket=0;
            if(S.Testing)Debug.Log($"R202 SUSPEND saved={ok} frames={run.size} clock={run.Length:F3}");
        }
        void Seal(float t){
            stopped=true;
            if(live.size<2){Status="可用回放过短";return;}
            live.Mark(t,R200Event.Expired?Moment.Timeout:Grid.PlayerOut?Moment.Cut:Moment.Finish);
            recent=live;ThisRace=true;
            bool saved=Store(folder,CompleteFile,live);
            Status=!saved?"本局回放仅保留至返回展厅":partial?"仅保留续赛后片段":"已保存回放";
            if(S.Testing){
                Debug.Log($"R202 COMPLETE saved={saved} frames={Frames} field={Count} seconds={Duration:F3} marks={MarkCount} partial={partial}");
                for(int i=0;i<MarkCount;i++)Debug.Log($"R202 MARK type={(int)recent.marks[i].type} at={MarkTime(i):F3}");
            }
        }
        // Fixed-width, little-endian, length-checked before allocating any chunks.
        // SHA-256 covers every byte after the digest. This is corruption detection.
        const int Header=88;
        static bool Finite(float n)=>n>=-float.MaxValue&&n<=float.MaxValue;
        static bool Valid(Key k){
            if(k.flags==Hidden)return true;
            float sq=k.rot.x*k.rot.x+k.rot.y*k.rot.y+k.rot.z*k.rot.z+k.rot.w*k.rot.w;
            return (k.flags&127)<=6&&sq>.98f&&sq<1.02f&&k.pos.sqrMagnitude<=100000f*100000f&&
                   k.metres>=-250&&k.metres<=24000;
        }
        static int Bytes(Run r)=>Header+4*r.field+5*r.events+r.size*(8+33*r.field);
        static bool HeaderValid(Run r){
            if(r.field!=1&&r.field!=4&&r.field!=6&&r.field!=8)return false;
            if(r.size<2||r.size>MaxFrames||r.events<1||r.events>MaxMarks||r.ticket<0||
                !(r.step>=Step&&r.step<=512)||!(r.offset>=0&&r.offset<1000000)||
                r.course< -2||r.course>6||(uint)r.mode>3||(uint)r.weather>4||(uint)r.kind>4||
                (r.laps!=2&&r.laps!=3)||r.course!=-2&&r.kind!=0||r.course!=-1&&r.mode!=3)return false;
            if(r.course==-1&&r.mode!=0&&r.field!=1||r.course>=0&&r.field!=1||
               r.course==-2&&(r.kind==4&&r.field!=1||r.kind>=1&&r.kind<=3&&r.field==1))return false;
            return Bytes(r)<=MaxBytes;
        }
        static bool ValidTime(int j,float t,float previous){
            return j==0?t==0:t>previous&&t<1000000;
        }
        static byte[] Encode(Run r){
            if(!HeaderValid(r))throw new InvalidDataException();
            byte[] bytes=new byte[Bytes(r)];
            using(var stream=new MemoryStream(bytes,true))
            using(var wr=new BinaryWriter(stream)){
                stream.Position=32;
                wr.Write(Magic);wr.Write(Version);wr.Write(r.field);wr.Write(r.mode);wr.Write(r.weather);
                wr.Write(r.course);wr.Write(r.kind);wr.Write(r.laps);wr.Write(r.size);wr.Write(r.events);
                wr.Write(r.step);wr.Write(r.offset);wr.Write(r.ticket);
                for(int i=0;i<r.field;i++){
                    int slot=r.slots[i];
                    if((uint)slot>=12||i>0&&slot!=R162Rivals.SlotFor(i-1))throw new InvalidDataException();
                    wr.Write(slot);
                }
                for(int i=0;i<r.events;i++){
                    var tag=r.marks[i];
                    if(!(tag.time>=(i==0?0:r.marks[i-1].time)&&tag.time<=r.Length)||(int)tag.type>=names.Length)
                        throw new InvalidDataException();
                    wr.Write(tag.time);wr.Write((byte)tag.type);
                }
                float previous=0;
                for(int j=0;j<r.size;j++){
                    float t=r.At(j);
                    if(!ValidTime(j,t,previous))throw new InvalidDataException();
                    wr.Write(t);wr.Write(r.Dash(j));previous=t;
                    for(int i=0;i<r.field;i++){
                        var k=r.Get(j,i);
                        if(!Valid(k)||i==0&&k.flags==Hidden)throw new InvalidDataException();
                        wr.Write(k.pos.x);wr.Write(k.pos.y);wr.Write(k.pos.z);
                        wr.Write(k.rot.x);wr.Write(k.rot.y);wr.Write(k.rot.z);wr.Write(k.rot.w);
                        wr.Write(k.metres);wr.Write(k.flags);
                    }
                }
                wr.Flush();
                if(stream.Position!=bytes.Length)throw new InvalidDataException();
                using(var sha=SHA256.Create())Buffer.BlockCopy(sha.ComputeHash(bytes,32,bytes.Length-32),0,bytes,0,32);
            }
            return bytes;
        }
        static Run Decode(byte[] data,long ticket){
            if(data==null||data.Length<Header||data.Length>MaxBytes)return null;
            using(var sha=SHA256.Create()){
                var digest=sha.ComputeHash(data,32,data.Length-32);
                for(int i=0;i<digest.Length;i++)if(data[i]!=digest[i])return null;
            }
            using(var stream=new MemoryStream(data,false))
            using(var rd=new BinaryReader(stream)){
                stream.Position=32;
                if(rd.ReadInt32()!=Magic||rd.ReadInt32()!=Version)return null;
                var r=new Run{field=rd.ReadInt32(),mode=rd.ReadInt32(),weather=rd.ReadInt32(),course=rd.ReadInt32(),
                    kind=rd.ReadInt32(),laps=rd.ReadInt32(),size=rd.ReadInt32(),events=rd.ReadInt32(),
                    step=rd.ReadSingle(),offset=rd.ReadSingle(),ticket=rd.ReadInt64()};
                if(r.ticket!=ticket||!HeaderValid(r)||Bytes(r)!=data.Length)return null;
                for(int i=0;i<r.field;i++){
                    int slot=rd.ReadInt32();if((uint)slot>=12||i>0&&slot!=R162Rivals.SlotFor(i-1))return null;
                    r.slots[i]=slot;
                }
                float last=0;
                for(int i=0;i<r.events;i++){
                    float t=rd.ReadSingle();int kind=rd.ReadByte();
                    if(kind>=names.Length||!(t>=last))return null;
                    r.marks[i]=new Marker{time=t,type=(Moment)kind};last=t;
                }
                float previous=0;
                for(int j=0;j<r.size;j++){
                    float t=rd.ReadSingle();
                    if(!ValidTime(j,t,previous))return null;
                    previous=t;r.Allocate(j,t);r.PushDash(j,rd.ReadUInt32());
                    for(int i=0;i<r.field;i++){
                        var k=new Key{
                            pos=new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle()),
                            rot=new Quaternion(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle()),
                            metres=rd.ReadSingle(),flags=rd.ReadByte()
                        };
                        if(!Valid(k)||i==0&&k.flags==Hidden)return null;
                        r.Set(j,i,k);
                    }
                }
                return last<=r.Length&&stream.Position==stream.Length?r:null;
            }
        }
        static Run Load(string root,string name,long ticket,out bool restored,out bool invalid){
            restored=invalid=false;
            for(int pass=0;pass<2;pass++){
                try{
                    string file=Path.Combine(root,name+(pass==1?".bak":""));
                    Profiles.Guard(file);
                    if(!File.Exists(file))continue;
                    invalid=true;
                    using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                        long length=input.Length;
                        if(length<Header||length>MaxBytes)continue;
                        using(var reader=new BinaryReader(input)){
                            byte[] bytes=reader.ReadBytes((int)length);
                            if(bytes.Length!=length)continue;
                            var run=Decode(bytes,ticket);
                            if(run==null)continue;
                            restored=pass==1;invalid=false;return run;
                        }
                    }
                }catch(Exception){invalid=true;}
            }
            return null;
        }
        static bool Store(string root,string name,Run run){
            if(string.IsNullOrEmpty(root)||root!=Profiles.Root)return false;
            string temp=null;bool created=false;
            try{
                Profiles.Guard(root);Directory.CreateDirectory(root);
                string path=Path.Combine(root,name),backup=path+".bak";
                temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                Profiles.Guard(temp);Profiles.Guard(path);Profiles.Guard(backup);
                byte[] bytes=Encode(run);
                using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                    created=true;fs.Write(bytes,0,bytes.Length);fs.Flush(true);
                    if(fs.Length!=bytes.Length)throw new IOException("length");
                    fs.Position=0;
                    for(int i=0;i<32;i++)if(fs.ReadByte()!=bytes[i])throw new IOException("digest");
                    using(var sha=SHA256.Create()){
                        var check=sha.ComputeHash(fs);
                        for(int i=0;i<32;i++)if(check[i]!=bytes[i])throw new IOException("data");
                    }
                }
                bool keepBackup=(name==CompleteFile?keepCompleteBackup:keepPendingBackup)==root;
                if(File.Exists(path))File.Replace(temp,path,keepBackup?null:backup);else File.Move(temp,path);
                if(name==CompleteFile)keepCompleteBackup=null;else keepPendingBackup=null;
                return true;
            }catch(Exception e){
                Debug.LogWarning("R202 replay write "+e.GetType().Name);
                return false;
            }finally{
                if(created)try{Profiles.Guard(temp);if(File.Exists(temp))File.Delete(temp);}catch(Exception){}
            }
        }
    }
}
