# Offline replay of CPU trajectory math. No scene or DLL output.
param([string]$Assets=(Join-Path $PSScriptRoot 'Assets'))
$ErrorActionPreference='Stop'
$raw=Get-Content -LiteralPath (Join-Path $Assets 'NEW_R10/Runtime/R173Wake.cs') -Raw
function Get-RainSource([string]$from,[string]$to){
    $first=$raw.IndexOf($from,[StringComparison]::Ordinal)
    $last=$raw.IndexOf($to,$first,[StringComparison]::Ordinal)
    if($first -lt 0 -or $last -le $first){throw $from}
    $raw.Substring($first,$last-$first)
}
$constants=Get-RainSource 'const int Limit' 'static readonly int Frame'
$state=Get-RainSource '[StructLayout' 'static RenderTexture target;'
$ring=Get-RainSource 'internal static void Begin(' 'internal static void Draw('
$ring=$ring.Replace('Mathf.Clamp01(','Clamp01(').Replace('Mathf.','System.Math.').Replace(')/System.Math.Sqrt(sq)',')/(float)System.Math.Sqrt(sq)')
$source=($constants+$state+$ring).Replace('.x','.X').Replace('.y','.Y').Replace('.z','.Z')
$wrapper=@"
using System;
using System.Numerics;
using System.Runtime.InteropServices;
public static class WakeCheck173 {
    const bool mat=true;
    static float Clamp01(float x)=>Math.Max(0,Math.Min(1,x));
    static int count,head,changed,step,Writers;
    static Vector3 centre;
    static bool reduced;
    internal struct Transform {public Vector3 position,forward;}
    // SOURCE
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Reset(){
        Array.Clear(patch,0,patch.Length);
        Array.Clear(data,0,data.Length);
        count=head=changed=step=Writers=0;
    }
    static void Tick(bool eco,float time,float z,bool missing=false,float flow=1,float speed=36){
        Begin(new Transform{position=new Vector3(1576,1,z),forward=Vector3.UnitZ},eco);
        if(missing)return;
        for(int j=0;j<32;j++){
            var p=centre+new Vector3((j%4-2)*1.6f,0,j/4);
            Track(j,p,.266f,speed,flow,.04f,time);
        }
    }
    public static string Run(){
        foreach(bool eco in new bool[]{false,true}){
            Reset();
            Tick(eco,0,0);
            Require(count==0,"unpaired");
            Tick(eco,.033f,1);
            Require(count==32&&Writers==-1,"32 writers");
            Require(Math.Abs(Vector3.Distance(data[0].p,data[1].p)-Reach*2)<.0003,"transverse width");
            Tick(eco,.066f,2,true);
            Tick(eco,.099f,3);
            Require(count==32,"missing ground");
            Tick(eco,.132f,16);
            Tick(eco,.388f,17);
            Require(count==32,"reset");
            Tick(eco,.421f,18,false,0);
            Tick(eco,.454f,19,false,1,0);
            Require(count==32,"dry or stopped");
        }
        Reset();
        Tick(true,0,0);
        Tick(true,.02f,.42f);
        Require(count==0,"eco spacing");
        Tick(true,.04f,.84f);
        Require(count==32,"eco accumulation");
        Reset();
        int frames=6000;
        for(int i=0;i<frames;i++){
            Tick(false,i/60f,i*.6f);
            Require(count==Math.Min((i*32),Limit),"live count");
            Require(head==(i*32)%Limit,"ring wrap");
            Require(changed<=Limit,"dirty limit");
        }
        Require(count==Limit&&Writers==-1,"ring capacity");
        float stop=(frames-1)/60f+Life+.001f;
        while(count>0&&expiry[(head-count+Limit)%Limit]<=stop)--count;
        Require(count==0,"last trace expired");
        return "CPU contact replay passed. "+frames+" steps, 32 contacts per step, "+Limit+" slots. Skips, teleports, dry and stationary rejection, both spacing thresholds, wraparound, expiry verified.";
    }
}
"@
Add-Type -TypeDefinition $wrapper.Replace('// SOURCE',$source)
[WakeCheck173]::Run()
