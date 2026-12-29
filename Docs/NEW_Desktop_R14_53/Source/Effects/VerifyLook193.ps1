#requires -Version 7.0
# The assembly is compiled in memory. Only vector arithmetic, the call
# envelope, elapsed time and a mock transformer are supplied by this harness.
param(
    [string] $Assets=(Join-Path $PSScriptRoot '../Assets')
)
$ErrorActionPreference='Stop'
$source=Get-Content -LiteralPath (Join-Path $Assets 'NEW_R10/Runtime/R145Abyss.cs') -Raw -Encoding utf8
$at=$source.IndexOf('void Rest()')
$end=$source.IndexOf('// Eyes and plates')
if($at -lt 0 -or $end -lt $at){throw 'missing response controller'}
$section=$source.Substring($at,$end-$at)
$code=@"
using System;
struct Vector2 {
 public float x,y;
 public Vector2(float a,float b){x=a;y=b;}
 public static Vector2 operator *(Vector2 a,float s)=>new Vector2(a.x*s,a.y*s);
 public static Vector2 zero=>new Vector2();
 public static Vector2 Lerp(Vector2 a,Vector2 b,float t)=>new Vector2(Mathf.Lerp(a.x,b.x,t),Mathf.Lerp(a.y,b.y,t));
}
struct Vector3 {
 public static Vector3 operator *(float k,Vector3 p)=>p*k;
 public static Vector3 operator -(Vector3 p)=>p*(-1);
 public static Vector3 Cross(Vector3 a,Vector3 b)=>new Vector3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
 public static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
 public float sqrMagnitude=>Dot(this,this);
 public float x,y,z;
 public Vector3(float a,float b,float c){x=a;y=b;z=c;}
 public static Vector3 operator *(Vector3 a,float f)=>new Vector3(f*a.x,f*a.y,f*a.z);
 public static Vector3 operator /(Vector3 a,float f)=>a*(1f/f);
 public static Vector3 operator +(Vector3 a,Vector3 b)=>new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
 public static Vector3 operator -(Vector3 a,Vector3 b)=>a+(b*(-1f));
 public float magnitude=>Mathf.Sqrt(x*x+y*y+z*z);
 public Vector3 normalized=>magnitude>.00001f?this/magnitude:new Vector3();
}
struct Vector4 {
 public static implicit operator Vector4(Vector3 v)=>new Vector4(v.x,v.y,v.z,0);
 public float x,y,z,w;
 public Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
 public static Vector4 zero=>new Vector4();
}
static class Mathf {
 public const float Rad2Deg=57.29578f;
 public static float Abs(float v)=>Math.Abs(v);
 public static float Exp(float v)=>(float)Math.Exp(v);
 public static float Sin(float v)=>(float)Math.Sin(v);
 public static float Sqrt(float v)=>(float)Math.Sqrt(v);
 public static float Max(float a,float b)=>Math.Max(a,b);
 public static float Clamp01(float a)=>Math.Min(Math.Max(a,0),1);
 public static float InverseLerp(float a,float b,float c)=>a==b?0:Clamp01((c-a)/(b-a));
 public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
 public static float SmoothStep(float a,float b,float t){
    t=Clamp01(t);return a+(b-a)*t*t*(3f-2f*t);
 }
}
class Node {
 public Vector3 right=new Vector3(0,-.05843687f,-.9982911f),up=new Vector3(0,.9982911f,-.05843687f),forward=new Vector3(1,0,0),lossyScale=new Vector3(22.6f,22.6f,22.6f);
 public static implicit operator bool(Node a)=>a!=null;
 public Vector3 position=new Vector3();
 public Vector3 InverseTransformDirection(Vector3 p)=>p;
}
struct Hinge {
 public Node bone;
 public Vector3 axis;
 public float angle;
 public void Set(float value){angle=value;}
}
public class TestReply193 {
 Node root=new Node();
 Vector3 pitchAxis=new Vector3(1,0,0),yawAxis=new Vector3(0,1,0);
 Vector4 pump,response,state,action,detail,pivotA,pivotB,rollA,rollB,upper;
 Vector2 aimA,aimB;
 float unit=1;
 float attention,heading,nod,age,whipDir,follow,down,fin,jaw;
 bool aware,waved;
 int looks;
 Hinge[] hinges=new Hinge[11];
 $section
 static void Check(bool value,string label){if(!value)throw new Exception(label);}
 static void Trial(int hz,float escort,bool low,float side){
   var t=new TestReply193();
   for(int i=0;i<t.hinges.Length;i++)t.hinges[i].bone=new Node();
   float dt=1f/hz, tail=0,reverse=0,breath=0,jaw=0,head=0;
   var point=new Vector3(side,-6,8);float delta=0,lid=0,flex=0,blink=-1,peak=0;
   float maxA=0,maxB=0,maxC=0,maxD=0;
   int mAt=0,gAt=0,jAt=0;
   for(int i=0;i<8*hz;i++){
      t.Stroke(dt*i,escort,1f,low,point,dt,42,i<2*hz?1f:0);
      t.Focus(point,dt,escort);
      var d=t.detail;
      foreach(var q in new[]{t.rollA,t.rollB}){
       Check(Math.Abs(q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w-1f)<2e-6f,"unit spin");
      }
      Check(d.x>=0&&d.y>=0&&d.x<7.15f&&d.y<7.15f,"angular clamp");
      Check(d.z>=0&&d.z<=1&&d.w>=0&&d.w<=1,"lid & muscle");
      delta=Math.Max(delta,Math.Abs(d.x-d.y));
      if(d.z>lid){lid=d.z;blink=i*dt;}
      if(t.upper.w>0)Check(Math.Abs(t.upper.w-1/(.095f*22.6f))<.00001f,"radius conversion");
      flex=Math.Max(flex,d.w);peak=Math.Max(peak,Math.Max(d.x,d.y));
      var feed=t.pump;
      Check(feed.x>=0&&feed.y>=0&&feed.z>=0&&feed.w>=0&&feed.x<=1&&feed.y<=1&&feed.z<=1&&feed.w<=1,"fraction");
      if(feed.x>maxA){maxA=feed.x;mAt=i;}
      if(feed.y>maxB){maxB=feed.y;gAt=i;}
      if(feed.z>maxC){maxC=feed.z;jAt=i;}
      maxD=Math.Max(maxD,feed.w);
      var v=t.response;
      Check(v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1&&v.z>=0&&v.z<=1,"weight");
      if(i==hz/5)Check(v.y>0&&t.hinges[9].angle>0&&v.w==0,"gaze begins before the tail");
      tail=Math.Max(tail,Math.Abs(v.w)); reverse=Math.Max(reverse,v.w);
      jaw=Math.Max(jaw,t.jaw);breath=Math.Max(breath,v.z);head=Math.Max(head,t.hinges[9].angle);
   }
   Check(maxA>.36f&&maxB>.29f&&maxC>.08f&&gAt>mAt&&jAt>mAt&&(low?maxD==0:maxD>.65f),"pump ordering");
   Check(delta>(side<12?.25f:1f)&&peak>2f&&lid>.85f&&(low?flex==0:flex>.72f),"paired eye and blink");
   Check(escort>0?blink<1.04f:blink>1.25f,"temperament");
   Check(t.looks==1&&tail>1.4f&&tail<=2.45f&&reverse>.55f&&breath>.74f&&jaw>1.85f&&jaw<4.1f&&head>1.3f&&head<6.35f,"full reply");
   Check(t.response.w==0&&t.state.x>0&&t.state.y<0&&t.heading>0,"settled");
   for(int i=0;i<8*hz;i++)t.Stroke(i*dt,escort,(i&1)==0?.14f:.18f,low,point,dt,0,0);
   Check(t.looks==1,"no retrigger");
   t.Stroke(0,escort,0,low,point,dt,0,0);
   Check(t.jaw==0&&t.response.x==0&&t.response.w==0&&t.looks==1,"rest");
   for(int i=0;i<hz;i++)t.Stroke(i*dt,escort,1,low,point*(-1f),dt,0,0);
   Check(t.looks==2&&t.heading<0&&t.state.x<0&&t.state.y>0,"retarget");
   t.ResetLook();
   Check(t.looks==0&&t.response.x==0&&t.detail.x==0&&t.detail.y==0&&t.detail.z==0&&t.detail.w==0&&t.pump.x==0&&t.pump.y==0&&t.pump.z==0&&t.pump.w==0,"reset");
   Console.WriteLine($"PASS {hz}Hz escort={escort} low={low} side={side} tail={tail:F4} jaw={jaw:F4} head={head:F4} inhale={breath:F4} spin={peak:F3} diff={delta:F3} lid={lid:F3} blink={blink:F3} flex={flex:F3} mouth={maxA:F3} gill={maxB:F3} jet={maxC:F3} wash={maxD:F3} times={mAt*dt:F3},{gAt*dt:F3},{jAt*dt:F3}");
 }
 public static void Run(){
    foreach(int hz in new[]{20,60,72,90,120,144})
     foreach(float a in new[]{0f,1f})foreach(bool low in new[]{false,true})foreach(float side in new[]{9f,18f})Trial(hz,a,low,side);
 }
}
"@
Add-Type -TypeDefinition $code -Language CSharp
[TestReply193]::Run()
