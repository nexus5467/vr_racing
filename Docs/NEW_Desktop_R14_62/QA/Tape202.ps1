# NEW R14.62. Independent PowerShell 7 process, synthetic telemetry only.
# Reads the production source and appends tests INSIDE the in-memory class.
# Replay files live under a fresh UUID in Output. No real save files touched.
param([string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'),[string]$Output=[IO.Path]::GetTempPath())
$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $Runtime 'R202Tape.cs'))
$source=$source.Substring(0,$source.LastIndexOf('    }'))
$source+=@'
        static int checks;
        static void Assert(bool pass,string title){
            checks++;
            if(!pass)throw new Exception(title);
        }
        static void Rehash(byte[] bytes){
            using(var sha=SHA256.Create())Buffer.BlockCopy(sha.ComputeHash(bytes,32,bytes.Length-32),0,bytes,0,32);
        }
        static void ProbeCut(){
            var a=new Run{field=1,laps=2,course=-1,size=4,events=1};
            for(int i=0;i<4;i++){
                a.Allocate(i,i);
                a.Set(i,0,new Key{pos=new Vector3(i,0,0),rot=Quaternion.identity,metres=2*i,flags=(byte)(i==0?0:i==2?129:1)});
            }
            recent=a;
            for(int i=0;i<4;i++)a.PushDash(i,PackDash(i*100,i*.25f,i-1));
            Assert(Dials(.999f).x==0&&Dials(1.999f).x==100&&Dials(2.5f).x==250,"instant dials at portals and resets");
            Assert(Dials(float.NaN).x==0&&Dials(-.1f).z==-1&&Dials(999).z==2,"clamped dial seeks");
            Assert(PackDash(float.NaN,-1,-8)==0&&PackDash(10000,2,999)==uint.MaxValue,"telemetry range");
            Assert(a.Sample(.99f,0,out var pos,out _,out var stage,out _)&&pos.x==0&&stage==0,"stage held");
            Assert(a.Sample(1f,0,out pos,out _,out stage,out _)&&pos.x==1&&stage==1,"stage instant");
            Assert(a.Sample(1.999f,0,out pos,out _,out stage,out _)&&pos.x==1,"reset held");
            Assert(a.Sample(2.5f,0,out pos,out _,out stage,out _)&&pos.x==2.5f,"smooth path");
            a.Set(3,0,new Key{pos=new Vector3(777,0,0),rot=Quaternion.identity,metres=8,flags=1});
            Assert(a.Sample(2.999f,0,out pos,out _,out _,out _)&&pos.x==2,"warp");
            a.Set(3,0,new Key{flags=Hidden});
            Assert(!a.Sample(3f,0,out pos,out _,out _,out _),"eliminated");
            Assert(!a.Sample(float.NaN,0,out pos,out _,out _,out _),"non-finite seek");
        }
        static void MaxPacket(){
            var r=new Run{field=8,mode=0,weather=3,course=-1,kind=0,laps=3,size=MaxFrames,events=MaxMarks};
            for(int i=1;i<r.field;i++)r.slots[i]=R162Rivals.SlotFor(i-1);
            for(int j=0;j<r.size;j++){
                r.Allocate(j,j*Step);
                r.PushDash(j,PackDash(j%256,.72f,j%8-1));
                for(int i=0;i<r.field;i++){
                    r.Set(j,i,new Key{pos=new Vector3(i,j*.01f,0),rot=Quaternion.identity,metres=j*.32f,flags=0});
                }
            }
            var bytes=Encode(r);
            Assert(bytes.Length<8*1024*1024,"archive cap");
            var restored=Decode(bytes,0);
            Assert(restored!=null&&restored.size==MaxFrames,"round trip");
            for(int j=0;j<r.size;j+=31){
                for(int i=0;i<r.field;i++){
                    Assert(restored.Sample(j*Step,i,out var pos,out _,out _,out float m)&&
                           pos.x==i&&pos.y==j*.01f&&m==j*.32f,"random seek across pages");
                }
            }
            float end=r.Length;
            for(int j=0;j<5;j++){
                r.Reduce();
                Assert(r.Length>=end-r.step&&r.At(0)==0,"adaptive density");
                Assert(r.Dash(1)==PackDash(2<<j,.72f,(2<<j)%8-1),"dash decimation synchronization");
                end=r.Length;
            }
            Assert(Decode(bytes,7)==null,"wrong ticket");
            Assert(Decode(new byte[16],0)==null&&Decode(new byte[MaxBytes+1],0)==null,"length check");
            bytes[bytes.Length-1]^=1;
            Assert(Decode(bytes,0)==null,"digest check");
            bytes[bytes.Length-1]^=1;
            // Deliberately malformed but internally consistent test fixtures.
            int at=Header+32+MaxMarks*5;
            Buffer.BlockCopy(BitConverter.GetBytes(float.NaN),0,bytes,at+8,4);
            Rehash(bytes);
            Assert(Decode(bytes,0)==null,"invalid pose");
            Buffer.BlockCopy(BitConverter.GetBytes(0f),0,bytes,at+4,4);
            Buffer.BlockCopy(BitConverter.GetBytes(int.MaxValue),0,bytes,64,4);
            Rehash(bytes);
            Assert(Decode(bytes,0)==null,"bad frame count");
        }

        static void StepRace(R164Race owner,int n){
            owner.Elapsed=n*.05f;
            owner.Progress=n*1.55f;
            owner.Stage=Math.Min(6,n/60);
            owner.Finished=n==420;
            var pilot=PlayerVehicleSwitcher.Test.CurrentCar;
            pilot.Body.velocity=new Vector3((n%100)*.5f,0,0);
            pilot.EngineRPM=900+10*n;
            pilot.CurrentGear=n/50-1;
            pilot.transform.position=new Vector3(owner.Progress,owner.Stage,0);
            owner.Passes=n>=45?1:0;
            R161Flight.Current.Flights=n>=385?1:0;
            R168Drift.Current.Entries=n>=110?1:0;
            R162Rivals.Current.ContactCount=n>=255?1:0;
            R162Rivals.TestDistance=owner.Progress;
            recorder.LateUpdate();
        }
        static void Fresh(R164Race o){
            Bind(o);
            recorder.Start();
        }
        public static string Trial(string root){
            R199Profiles.Root=root;
            var o=new R164Race{Started=true};
            Hall();
            Assert(!Ready&&!ThisRace&&Duration==0&&MarkCount==0,"fresh player");
            foreach(int field in new[]{1,4,6,8}){
                foreach(int route in new[]{-1,-2}){
                    ResetTape();
                    R199Resume.Resumed=false;
                    R198Desert.Active=route==-2;
                    R196Practice.Active=route==-2;
                    R200Event.Kind=route==-2&&field>1?1:0;
                    Grid.Cars=field;
                    Grid.Racing=route==-2&&field>1;
                    R164Race.FieldSize=field;
                    o=new R164Race{Started=true,EventMode=route==-2?3:0};
                    Fresh(o);
                    for(int j=0;j<420;j++){
                        StepRace(o,j);
                        if(j%7==0)StepRace(o,j);
                    }
                    StepRace(o,420);
                    Finish(o);Finish(o);
                    Assert(Ready&&ThisRace&&Count==field&&Duration==21&&Course==route&&Frames==421,"recording");
                    Assert(MarkName(0)=="发车"&&MarkName(MarkCount-1)=="冲线","edge markers");
                    for(int i=0;i<field;i++){
                        Assert(Pose(8.5f,i,out var p,out var q,out _,out var metres)&&
                               q.w==1&&Math.Abs(metres-263.5f)<.01f,"position");
                    }
                    Hall();
                    Assert(Ready&&!ThisRace&&Frames==421&&Slot(0)==0&&Duration==21,"disk");
                    var tach=Dials(8.5f);
                    Assert(Math.Abs(tach.x-126)<.04f&&Math.Abs(tach.y-2600f/8000f)<.0001f&&tach.z==2&&tach.w==0,"speed, RPM and gear after reload");
                    Assert(Dials(0).z==-1&&Dials(2.499f).z==-1&&Dials(2.5f).z==0,"reverse to neutral");
                    Assert(Math.Abs(Dials(3.225f).x-(64.5f*1.8f))<.05f,"dial interpolation");
                    if(route==-1){
                        Assert(MarkCount==6&&MarkName(1)=="超车"&&MarkName(2)=="漂移"&&
                               MarkName(3)=="碰撞"&&MarkName(4)=="飞跃"&&MarkName(5)=="冲线","highlights");
                    }
                }
            }
            R202Replay.Pending=true;Bind(new R164Race());R202Replay.Pending=false;
            Assert(Ready&&Frames==421&&Count==8,"view never starts recording");
            var ticket=new R199Resume.Save{elapsed=7,utc=44444};
            o=new R164Race{Started=true,EventMode=3};Fresh(o);
            for(int n=0;n<=140;n++)StepRace(o,n);
            Suspend(o,ticket);
            Assert(!Ready,"suspension not a finish");
            Hall();
            Assert(Ready&&Duration==21,"suspension did not disturb previous race");
            R199Resume.Resumed=true;R199Resume.Data=ticket;
            o=new R164Race{Started=true,EventMode=3};Fresh(o);
            for(int n=140;n<=420;n++)StepRace(o,n);
            Assert(Ready&&Duration==21&&Frames==421&&MarkName(2)=="续赛","resume");
            Assert(Math.Abs(Dials(1).x-36)<.04f&&Math.Abs(Dials(12).x-72)<.04f,"dials across resume");
            ticket.utc++;o=new R164Race{Started=true,EventMode=3};Fresh(o);
            for(int n=140;n<=420;n++)StepRace(o,n);
            Assert(Ready&&Duration==14&&Frames==281&&MarkName(0)=="续赛","prefix rejected");
            string file=System.IO.Path.Combine(root,"race202.bin");
            File.WriteAllBytes(file,new byte[]{1,2,3,4});
            Hall();Assert(Ready&&Duration==21&&Status.Contains("备用"),"backup restore");
            // Simulate an access failure and invalid telemetry. The
            // previously validated backup must still be usable.
            string savedBackup=keepCompleteBackup;
            Assert(savedBackup==root,"backup protected");
            Assert(Store(root,CompleteFile,recent),"repair primary");
            Assert(Decode(File.ReadAllBytes(file+".bak"),0)!=null,"good backup not replaced with corrupt primary");
            var primary=File.ReadAllBytes(file);
            Profiles.Block=true;
            Assert(!Store(root,CompleteFile,recent),"guard rejects write");
            Profiles.Block=false;
            Assert(Convert.ToBase64String(primary)==Convert.ToBase64String(File.ReadAllBytes(file)),"primary survives refused write");
            var validSlot=recent.slots[0];
            recent.slots[0]=99;
            Assert(!Store(root,CompleteFile,recent),"invalid slot rejected");
            recent.slots[0]=validSlot;
            float priorMark=recent.marks[0].time;
            recent.marks[0].time=100000;
            Assert(!Store(root,CompleteFile,recent),"invalid mark rejected");
            recent.marks[0].time=priorMark;
            Assert(Convert.ToBase64String(primary)==Convert.ToBase64String(File.ReadAllBytes(file)),"primary survives invalid packet");
            Assert(Debug.Warnings==3,"caught write failures");
            File.WriteAllBytes(file,new byte[]{1,2,3,4});
            File.WriteAllBytes(file+".bak",new byte[]{4,3,2,1});
            Hall();Assert(!Ready&&!ThisRace&&Status.Contains("无法"),"corruption");
            // A prior two-lap race must not interfere with a seven-stage resume.
            R199Resume.Resumed=false;
            R198Desert.Active=R196Practice.Active=Grid.Racing=false;
            R200Event.Kind=0;R200Event.Laps=2;R164Race.FieldSize=8;
            o=new R164Race{Started=true};Fresh(o);
            for(int n=0;n<=140;n++)StepRace(o,n);
            ticket.utc++;
            Suspend(o,ticket);
            Hall();
            R200Event.Laps=3;
            R199Resume.Resumed=true;
            o=new R164Race{Started=true};Fresh(o);
            for(int n=140;n<=420;n++)StepRace(o,n);
            Assert(Ready&&Duration==21&&Frames==421&&Course==-1,"unused lap field on full resume");
            ProbeCut();
            MaxPacket();
            return $"PASS {checks} assertions, 8 synthetic sets, 1/4/6/8 cars, 5 highlight types, v2 speed/RPM/gear, rewind and portal discontinuities, full and partial resume, backup, blocked writes, malformed and oversized inputs, max packet {Header+32+MaxMarks*5+MaxFrames*(8+33*8)} bytes";
        }
    }
}
'@
$source+=@'
namespace UnityEngine{
    public class DisallowMultipleComponent:Attribute{}
    public class DefaultExecutionOrder:Attribute{public DefaultExecutionOrder(int priority){}}
    public enum RuntimeInitializeLoadType{SubsystemRegistration}
    public class RuntimeInitializeOnLoadMethod:Attribute{public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType t){}}
    public class Object{public static implicit operator bool(Object o)=>o!=null;}
    public class GameObject{
        public T AddComponent<T>() where T:new()=>new T();
    }
    public class MonoBehaviour:Object{
        public GameObject gameObject=new GameObject();
        public bool TryGetComponent<T>(out T component){component=default;return false;}
        public T FindObjectOfType<T>()=>(T)(object)VRRacing.Desktop.PlayerVehicleSwitcher.Test;
    }
    public static class Debug{
        public static void Log(string msg){}
        public static int Warnings;
        public static void LogWarning(string msg){Warnings++;}
    }
    public static class Mathf{
        public static float Abs(float a)=>Math.Abs(a);
        public static float Clamp(float a,float b,float c)=>Math.Clamp(a,b,c);
        public static float Lerp(float a,float b,float t)=>a+(b-a)*t;
        public static float Max(float a,float b)=>Math.Max(a,b);
        public static float Floor(float a)=>MathF.Floor(a);
    }
    public struct Vector4{
        public float x,y,z,w;
        public Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
    }
    public class Rigidbody:Object{public Vector3 velocity;}
    public struct Vector3{
        public float x,y,z;
        public Vector3(float a,float b,float c){x=a;y=b;z=c;}
        public static Vector3 zero=>default;
        public float magnitude=>MathF.Sqrt(sqrMagnitude);
        public float sqrMagnitude=>x*x+y*y+z*z;
        public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>
            new Vector3(Mathf.Lerp(a.x,b.x,t),Mathf.Lerp(a.y,b.y,t),Mathf.Lerp(a.z,b.z,t));
    }
    public struct Quaternion{
        public float x,y,z,w;
        public Quaternion(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
        public static Quaternion identity=>new Quaternion(0,0,0,1);
        public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>a;
    }
    public class Transform:Object{
        public Vector3 position;
        public Quaternion rotation=Quaternion.identity;
    }
}
namespace VRRacing.Desktop{
    public static class R195Session{public static bool Testing=true,Enabled=true;}
    public static class R199Profiles{
        public static string Root;
        public static bool Block;
        public static void Guard(string path){
            if(Block)throw new IOException("fixture guard");
            if(path!=Root&&Path.GetDirectoryName(path)!=Root)throw new InvalidDataException("path");
        }
    }
    public class PlayerVehicleSwitcher:UnityEngine.Object{
        public static PlayerVehicleSwitcher Test=new PlayerVehicleSwitcher();
        public int CurrentIndex;
        public class Car:UnityEngine.Object{
            public Transform transform=new Transform();
            public Rigidbody Body=new Rigidbody();
            public float EngineRPM,MaxRPM=8000;
            public int CurrentGear;
            public T GetComponent<T>()=>(T)(object)Body;
        }
        public Car CurrentCar=new Car();
    }
    public class R164Race:MonoBehaviour{
        public static string StageName(int n)=>"course";
        public static int FieldSize;
        public int Slot,Stage,EventMode,Passes,CleanDrifts;
        public bool Started,Finished;
        public float Elapsed,Progress;
    }
    public class R162Rivals:MonoBehaviour{
        public static R162Rivals Current=new R162Rivals();
        public static float TestDistance;
        public static int SlotFor(int i)=>i==0?0:i==1||i==3?1:i==2||i==4?5:i==5?9:10;
        public bool Running=true;
        public int ContactCount,RivalHitCount;
        public Transform DriverRoot(int i)=>new Transform{position=new Vector3(TestDistance,0,i+1)};
        public float CourseMetres(int i)=>TestDistance;
        public int Stage(int i)=>2;
    }
    public class R168Drift:MonoBehaviour {public static R168Drift Current=new R168Drift();public int Entries;}
    public class R161Flight:MonoBehaviour {public static R161Flight Current=new R161Flight();public int Flights;}
    public static class R164Course{public static bool Relocated=false,Ready=true;}
    public static class R170Weather{public static int Mode=1;}
    public static class R195Event{public static string ModeName(int m)=>"mode";}
    public static class R196Practice{public static bool Active,Completed;public static int Stage=1;}
    public static class R198Desert{public static bool Active;}
    public static class R199Resume{
        public class Save{public float elapsed;public long utc;}
        public static bool Pending,Resumed;
        public static Save Data;
    }
    public static class R199SandRace{
        public static int PlayerHits,RivalHits,Passes,Cars;
        public static bool Racing,PlayerOut;
        public static bool ReplayPose202(int id,out Vector3 pos,out Quaternion rot,out float station){
            station=R162Rivals.TestDistance;pos=new Vector3(station,0,id+1);rot=Quaternion.identity;return true;
        }
    }
    public static class R200Event{
        public static int Kind,Laps=3;
        public static bool Expired;
        public static string Name(int k)=>"event";
    }
    public static class TapeFixture{public static string Trial(string root)=>R202Tape.Trial(root);}
    public static class R202Replay{public static bool Pending,Active;}
}
'@
Add-Type -TypeDefinition $source -IgnoreWarnings -WarningAction SilentlyContinue
$dir=[IO.Directory]::CreateDirectory((Join-Path $Output ("tape-"+[guid]::NewGuid().ToString("N"))))
[VRRacing.Desktop.TapeFixture]::Trial($dir.FullName)
