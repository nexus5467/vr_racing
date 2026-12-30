param(
    [Parameter(Mandatory=$true)][string]$Managed,
    [string]$Output=(Join-Path $PSScriptRoot 'Traces194.csv')
)
$ErrorActionPreference='Stop'
$dll=(Get-Item -LiteralPath (Join-Path $Managed 'UnityEngine.CoreModule.dll')).FullName
Add-Type -Path $dll

function New-Envelope194([string]$id) {
    $lines=[IO.File]::ReadAllText((Join-Path $PSScriptRoot "Comfort$id.txt")).Replace("`r",'').Split("// LateUpdate sample`n")
    if($lines.Length -ne 2){throw "Missing sample divider $id"}
    return @"
    class Rig$id {
$($lines[0])
        public Sample Step(float elapsed, float clock, float speed, float yaw, float sideways, bool sliding, float brake, bool wall, bool inFlight) {
            var Time = new Clock {unscaledDeltaTime=elapsed, fixedTime=clock};
            var v = new Velocity {magnitude=speed};
            float dt = Mathf.Min(.05f, elapsed);
            const bool struck = false;
            const float pitch = 0;
            float demand = TurnDemand(speed, yaw, sideways);
$($lines[1])
            return new Sample {edge=edge, load=bend193.Load, limit=BankLimit, cue=response.transient};
        }
    }
"@
}

$code=@"
using System;
using UnityEngine;
public static class Replay194 {
    struct Clock { public float unscaledDeltaTime,fixedTime; }
    struct Velocity { public float magnitude; }
    struct Sample { public float edge,load,limit,cue; }
$(New-Envelope194 193)
$(New-Envelope194 194)
    static void Require(bool ok,string detail){ if(!ok) throw new Exception(detail); }
    public static string Run() {
        var rows = new System.Text.StringBuilder();
        rows.AppendLine("hz,scenario,seconds,frame_ms,yaw_rad_s,slip_m_s,sliding,edge193,edge194,load193,load194,bank_limit193,bank_limit194");
        foreach(int hz in new[]{60,72,90,120,144}){
            foreach(string kind in new[]{"chain","hitch","ramp","exit","pause","flight","brake","low","grip","mirror","straight","busy"}){
                var oldRig = new Rig193();
                var newRig = new Rig194();
                double time=0, clock=0;
                int lag=0;
                float oldFloor=1, newFloor=1;
                bool control=kind=="grip"||kind=="brake"||kind=="low"||kind=="straight";
                for(int n=0;time<6.0-1e-6;n++){
                    double delta = 1.0/hz;
                    if(kind=="hitch" && lag<3 && time>=.81+lag){
                        delta=lag==0?.040:lag==1?.055:.085;
                        lag++;
                    }
                    if(kind=="pause" && lag==0 && time>=.58){delta=.15;lag++;}
                    clock+=Math.Min(delta,.05);
                    float fixedTime=(float)(Math.Floor(clock*120+1e-6)/120);
                    float t=(float)(time+delta);
                    float p=t%1f;
                    float side=(((int)t&1)==0?1f:-1f)*(kind=="mirror"?-1f:1f);
                    float speed=kind=="low"?16f:40f;
                    bool active=t<3.56f && (kind!="exit"||t<.56f) && kind!="brake" && kind!="straight";
                    bool full=active && p<.56f;
                    bool sliding=full && kind!="grip";
                    float yaw=side*(full?.70f:active && p>.73f?-.13f:0f);
                    float slip=side*(full?3.50f:0f);
                    // Oscillating lock with a short load dropout and no fresh slide.
                    if(kind=="busy" && t>.55f){
                        sliding=false;
                        yaw=.105f*Mathf.Sin(t*43f);
                        slip=0f;
                    }
                    if(kind=="ramp" && active){
                        float fall=Mathf.Clamp01((p-.46f)/.20f);
                        float rise=Mathf.Clamp01((p-.8f)/.20f);
                        yaw=side*(.70f*(1-fall-rise)-.14f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.63f,.76f,p))*(1-rise));
                        slip=side*3.5f*(1-fall-rise);
                        sliding=p<.60f||p>.91f;
                    }
                    bool wall=kind=="brake" && p<.04f && t<3.1f;
                    float brake=kind=="brake"&&p<.5f&&t<3.1f?1f:0f;
                    bool fly=kind=="flight"&&t>.57f&&t<.98f;
                    var a=oldRig.Step((float)delta,fixedTime,speed,yaw,slip,sliding,brake,wall,fly);
                    var b=newRig.Step((float)delta,fixedTime,speed,yaw,slip,sliding,brake,wall,fly);
                    string id=kind+"/"+hz+" Hz "+t;
                    Require(a.cue==b.cue,"brake / contact changed "+id);
                    Require(b.edge>=0 && b.edge<=1 && b.load>=0 && b.load<=1 && b.limit>=0 && b.limit<=.1f,"range "+id);
                    if(control)Require(a.edge==b.edge && a.load==b.load && a.limit==b.limit,"control "+id);
                    if(t>5.6f||(kind=="busy" && t>1.8f))Require(b.load==0&&b.edge==0,"release "+id);
                    if((fly||delta>.12)&&b.load!=0)throw new Exception("reset "+id);
                    if(t>=.50f&&t<3.40f){oldFloor=Mathf.Min(oldFloor,a.load);newFloor=Mathf.Min(newFloor,b.load);}
                    rows.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                     "{0},{1},{2:F6},{3:F4},{4:F4},{5:F4},{6},{7:F7},{8:F7},{9:F7},{10:F7},{11:F7},{12:F7}\n",
                      hz,kind,t,delta*1000,yaw,slip,sliding?1:0,a.edge,b.edge,a.load,b.load,a.limit,b.limit);
                    time+=delta;
                }
                if(kind=="chain"||kind=="mirror"||kind=="hitch")
                    Require(newFloor>oldFloor+.08f,"weak handoff "+kind+"/"+hz);
            }
        }
        return rows.ToString().Replace("\r\n","\n");
    }
}
"@
Add-Type -TypeDefinition $code -ReferencedAssemblies @($dll,"$PSHOME/ref/netstandard.dll","$PSHOME/ref/System.Runtime.dll") -CompilerOptions '/optimize','/warn:0'
[IO.File]::WriteAllText([IO.Path]::GetFullPath($Output),[Replay194]::Run(),[Text.UTF8Encoding]::new($false))
Get-FileHash -Algorithm SHA256 -LiteralPath $Output
