# NEW R14.61. Run in a fresh PowerShell 7 process with the three release
# sources. No writes to Unity settings, saves, source or player assemblies.
# Fake wheel contacts and weather test the applied multipliers, not lap times.
param([string]$Runtime=(Join-Path $PSScriptRoot '../../../Assets/NEW_R10/Runtime'))
$ErrorActionPreference='Stop'
$code=@'
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using VRRacing.Desktop;
namespace UnityEngine {
    public class DisallowMultipleComponent:Attribute{}
    public class DefaultExecutionOrder:Attribute{public DefaultExecutionOrder(int i){}}
    public class Object {public static implicit operator bool(Object t)=>t!=null;}
    public class MonoBehaviour:Object{
        public bool enabled=true,isActiveAndEnabled=true;
        public Transform transform=new Transform();
        public MonoBehaviour gameObject=>this;
        readonly Dictionary<Type,object> parts=new Dictionary<Type,object>();
        public T AddComponent<T>()where T:class,new(){
            var t=new T();parts[typeof(T)]=t;return t;
        }
        public T GetComponent<T>()where T:class=>parts.TryGetValue(typeof(T),out var v)?v as T:null;
    }
    public struct Vector3{
        public float x,y,z;
        public Vector3(float a,float b,float c){x=a;y=b;z=c;}
        public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        public static Vector3 operator-(Vector3 a,Vector3 b)=>new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
        public float sqrMagnitude=>Dot(this,this);
        public float magnitude=>MathF.Sqrt(sqrMagnitude);
        public static Vector3 zero=>default;
    }
    public class Transform {
        public Vector3 position,up=new Vector3(0,1,0);
        public Vector3 InverseTransformPoint(Vector3 x)=>x;
    }
    public class Rigidbody:MonoBehaviour {
        public bool isKinematic;
        public Vector3 position,velocity;
        public Vector3 GetPointVelocity(Vector3 at)=>velocity;
    }
    public struct WheelHit{
        public Vector3 point,normal,sidewaysDir,forwardDir;
        public float forwardSlip,sidewaysSlip,force;
    }
    public struct WheelFrictionCurve {public float stiffness;}
    public class WheelCollider:MonoBehaviour{
        public float sprungMass=350,rpm,radius=.3f,brakeTorque;
        public WheelFrictionCurve sidewaysFriction,forwardFriction;
    }
    public static class Time {public const float fixedDeltaTime=.02f;}
    public static class Mathf{
        public const float PI=MathF.PI;
        public static float Min(float x,float y)=>MathF.Min(x,y);
        public static float Max(float x,float y)=>MathF.Max(x,y);
        public static float Abs(float x)=>MathF.Abs(x);
        public static float Sign(float x)=>x>=0?1:-1;
        public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
        public static float Clamp01(float x)=>Clamp(x,0,1);
        public static float InverseLerp(float a,float b,float x)=>a==b?0:Clamp01((x-a)/(b-a));
        public static float Lerp(float a,float b,float x)=>a+(b-a)*Clamp01(x);
        public static float MoveTowards(float a,float b,float k)=>a+Clamp(b-a,-k,k);
    }
}
namespace PG {
    public class Wheel:MonoBehaviour{
        public bool IsGrounded=true;
        public float ForwardSlipNormalized,SidewaysSlipNormalized,MaxBrakeTorque;
        public WheelHit GetHit=>new WheelHit{normal=new Vector3(0,1,0),force=3433.5f,
            forwardDir=new Vector3(0,0,1),sidewaysDir=new Vector3(1,0,0)};
    }
    public partial class CarController:MonoBehaviour{
        public float MaxMotorTorque,CurrentSpeed;
        public int CurrentGear=2;
        public bool InHandBrake,FlightHold;
        public Wheel[] DriveWheels=new Wheel[2];
        public class TestEngine{public float MaxMotorTorque=420;}
        public TestEngine Engine=new TestEngine();
    }
}
namespace VRRacing.Desktop {
    public static class R201Bank {
        public static int selected;
        public static int[] levels=new int[3];
        public static int Equipped(int slot,int part)=>slot==selected?levels[part]:0;
    }
    public static class R195Session{public static int Mode;}
    public static class R200Event{public static bool Timed;}
    public static class R196Practice{public static bool Active;}
    public static class R199SandRace{public static bool Racing;}
    public class R161Flight:MonoBehaviour{public static R161Flight Current;public bool InAir,LockVehicle;}
    public class R164Race:MonoBehaviour{public static R164Race Current;}
    public static class R164Course{public static bool Relocated;}
    public static class R168Drift{
        public static bool soft;
        public static bool ProtectedView(R164Race r)=>soft;
    }
    public static class R169Effects{public static void Install(R169Thermal t){}}
    public static class R170Weather {
        public static bool wet;
        public static void ResetWheel(int i){}
        public static float GripAt(int i)=>wet?.74f:1;
        public static float LongitudinalAt(int i)=>wet?.80f:1;
        public static void Contact(int i,int slot,Vector3 p,float speed,float load,bool soft,float dt){}
    }
    public class R171ABS {
        public static void Select(PG.CarController car){}
        public static void Free(int i){}
        public static bool Begin(PG.CarController car,bool skip,float dt)=>!skip;
        public static void End(){}
        public static float HydroAt(int i)=>R170Weather.wet?i/3f:0;
        public static float Limit(int i,float torque,float max,float v,float u,float s,float l,bool vr,float dt)=>.80f*torque;
    }
}
'@
foreach($item in 'R165Balance.cs','R169Thermal.cs','R201Tune.cs'){
    $s=[IO.File]::ReadAllText((Join-Path $Runtime $item))
    $code+="`n"+$s.Substring($s.IndexOf('namespace '))
}
$code+=@'

public static class Tune201Tests {
    static int checks,combinations;
    static void Assert(bool ok,string note){
        checks++;
        if(!ok)throw new Exception(note+" / slot "+R201Bank.selected);
    }
    static void Same(float value,float expected,string msg){
        Assert(Math.Abs(value-expected)<.00002f,msg);
    }
    static void Level(int p,int b,int g){
        R201Bank.levels[0]=p;R201Bank.levels[1]=b;R201Bank.levels[2]=g;
    }
    static void Policy(int mode,bool practice=false,bool grid=false,bool timed=false){
        R195Session.Mode=mode;R196Practice.Active=practice;R199SandRace.Racing=grid;R200Event.Timed=timed;
    }
    static void IsStock(int slot){
        var v=R201Tune.Resolve(slot);Assert(v.Power==1&&v.Brake==1&&v.Grip==1,"stock required");
    }
    static bool Label(int slot,int part,int level,float f){
        string s=R201Tune.Effect(slot,part,level);
        return level==0?s=="原厂":s.EndsWith("+"+((f-1)*100).ToString("0.0",CultureInfo.InvariantCulture)+"%");
    }
    public static string[] Run(){
        var result=new List<string>();
        var unique=new HashSet<string>();
        var names=new HashSet<string>();
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var update=typeof(R169Thermal).GetMethod("FixedUpdate",flags);
        var disable=typeof(R169Thermal).GetMethod("OnDisable",flags);
        Policy(0);
        IsStock(-1);IsStock(12);IsStock(999);
        Assert(R201Tune.Name(0,3)==""&&R201Tune.Effect(0,1,-1)==""&&R201Tune.Effect(12,0,1)==""&&
            R201Tune.Effect(8,0,4)==""&&R201Tune.Name(-1,0)=="","bad input");
        result.Add("slot,level,power,brake,grip");
        for(int slot=0;slot<12;slot++){
            var car=new PG.CarController();
            car.CurrentSpeed=25;
            var body=car.AddComponent<Rigidbody>();body.velocity=new Vector3(0,0,25);
            var hubs=new WheelCollider[4];
            var wheels=new PG.Wheel[4];
            for(int i=0;i<4;i++){
                var wc=hubs[i]=new WheelCollider();
                wc.transform.position=new Vector3(i%2==0?-1:1,0,i<2?1:-1);
                wc.rpm=25*30f/(Mathf.PI*wc.radius);
                wheels[i]=wc.AddComponent<PG.Wheel>();wheels[i].MaxBrakeTorque=1000+100*i;
            }
            R169Thermal.Install(car,slot,hubs);
            var hook=car.GetComponent<R169Thermal>();
            R201Bank.selected=slot;
            Level(-1,99,4);IsStock(slot);
            Level(0,0,0);car.SetGridTorque(slot);float baseline=car.MaxMotorTorque;
            var power=new float[4];var brake=new float[4];var grip=new float[4];
            for(int part=0;part<3;part++)Assert(names.Add(R201Tune.Name(slot,part)),"shared part name");
            for(int k=0;k<=3;k++){
                Level(k,k,k);var kit=R201Tune.Resolve(slot);
                power[k]=kit.Power;brake[k]=kit.Brake;grip[k]=kit.Grip;
                if(k==0)IsStock(slot);
                else Assert(kit.Power>power[k-1]&&kit.Brake>brake[k-1]&&kit.Grip>grip[k-1],"non-monotonic");
                Assert(kit.Power<=1.105f&&kit.Brake<=1.085f&&kit.Grip<=1.055f,"safety cap");
                Assert(Label(slot,0,k,kit.Power)&&Label(slot,1,k,kit.Brake)&&Label(slot,2,k,kit.Grip),"UI mismatch");
                result.Add(FormattableString.Invariant($"{slot},{k},{kit.Power:F3},{kit.Brake:F3},{kit.Grip:F3}"));
            }
            Assert(unique.Add(result[result.Count-1].Substring(slot>=10?3:2)),"duplicate package");
            IsStock((slot+1)%12);
            Policy(1);IsStock(slot); // full time trial
            Policy(3,true);IsStock(slot); // practice incl. desert solo
            Policy(3,true,false,true);IsStock(slot); // timed
            Policy(3,true,true);Same(R201Tune.Resolve(slot).Grip,grip[3],"sand field");
            Policy(3);Same(R201Tune.Resolve(slot).Power,power[3],"free");
            Policy(2);Same(R201Tune.Resolve(slot).Brake,brake[3],"drift");
            Policy(0);
            for(int p=0;p<4;p++)for(int b=0;b<4;b++)for(int g=0;g<4;g++){
                Level(p,b,g);combinations++;
                for(int repeat=0;repeat<2;repeat++){
                    R168Drift.soft=repeat==1;
                    car.SetGridTorque(slot);
                    Same(car.MaxMotorTorque/baseline,power[p],"applied torque");
                    // PG resets these curves each physics frame. Brake torque
                    // starts from the persistent cap captured during install.
                    foreach(var wc in hubs){
                        wc.forwardFriction.stiffness=1;wc.sidewaysFriction.stiffness=.58f;
                    }
                    update.Invoke(hook,null);
                    for(int i=0;i<4;i++){
                        Same(wheels[i].MaxBrakeTorque/(1000+100*i),brake[b],"service brake");
                        Same(hubs[i].forwardFriction.stiffness,grip[g],"applied longitudinal");
                        Same(hubs[i].sidewaysFriction.stiffness,.58f*grip[g],"preserve drift");
                    }
                }
            }
            var full=R201Tune.Resolve(slot);
            Assert(full.Drive(5,true)<full.Drive(5,false)&&full.Service(8,true)<full.Service(8,false),"comfort");
            car.CurrentGear=-1;car.SetGridTorque(slot);Same(car.MaxMotorTorque,210,"reverse");
            car.CurrentGear=2;car.FlightHold=true;car.SetGridTorque(slot);Same(car.MaxMotorTorque,baseline,"air");
            car.FlightHold=false;
            R170Weather.wet=true;
            foreach(var wc in hubs){
                wc.forwardFriction.stiffness=1;wc.sidewaysFriction.stiffness=1;wc.brakeTorque=400;
            }
            update.Invoke(hook,null);
            for(int i=0;i<4;i++){
                float effective=1+(grip[3]-1)*(1-i/3f);
                Same(hubs[i].brakeTorque,320,"ABS pass through");
                Same(wheels[i].MaxBrakeTorque/(1000+100*i),brake[3]*(.24f+.76f*.8f),"wet brake");
                Same(hubs[i].forwardFriction.stiffness,.8f*effective,"wet long");
                Same(hubs[i].sidewaysFriction.stiffness,.74f*effective,"wet lateral");
            }
            R170Weather.wet=false;
            car.InHandBrake=true;
            update.Invoke(hook,null);
            Same(wheels[3].MaxBrakeTorque/1300,1,"handbrake base");
            car.InHandBrake=false;
            Level(0,0,0);car.SetGridTorque(slot);Same(car.MaxMotorTorque,baseline,"factory reset");
            Level(3,3,3);update.Invoke(hook,null);
            disable.Invoke(hook,null);
            for(int i=0;i<4;i++)Same(wheels[i].MaxBrakeTorque,1000+100*i,"restore");
        }
        result.Add($"PASS {checks} checks, {combinations} combinations, {names.Count} component names, {unique.Count} packages");
        return result.ToArray();
    }
}
'@
Add-Type -TypeDefinition $code -IgnoreWarnings -WarningAction SilentlyContinue
[Tune201Tests]::Run()
