param([Parameter(Mandatory=$true)][string]$Managed,[string]$Output=(Join-Path $PSScriptRoot '../Reports/Comfort193.csv'))
$ErrorActionPreference='Stop'
$dll=(Get-Item -LiteralPath (Join-Path $Managed 'UnityEngine.CoreModule.dll')).FullName
Add-Type -Path $dll
$before=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Comfort192.txt')).Replace('struct Transients191','struct Previous')
$after=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Comfort193.txt')).Replace('struct Transients191','struct Latest')
$code=@"
using System;
using UnityEngine;
public class TestComfort192 {
    $before
    $after
    public static string Run() {
        var s = new System.Text.StringBuilder();
        s.AppendLine("hz,scenario,t,old,new,settle");
        foreach(int hz in new[]{60,72,90,120,144}){
            foreach(string kind in new[]{"chain","contact","apex"}){
                var prev = new Previous();
                var now = new Latest();var bend=new Bend193();
                float dt=1f/hz;
                for(int n=0;n<6*hz;n++){
                    float t=n*dt;
                    bool slide=kind=="chain" && t<4 && t%1f<.74f;
                    bool hit=kind=="contact" && t<.48f && t%.11f<.04f;
                    float speed=kind=="chain"?40:kind=="apex"?25:32;
                    float turn=kind=="chain"?(slide?.94f:0):kind=="apex"&&t<.64f?.94f:0;
                    float old=prev.Step(dt,speed,0,hit,slide,turn);
                    float cur=now.Step(dt,speed,0,hit,slide,turn);
                    if(Math.Abs(old-cur)>.0001f)throw new Exception("common envelope");
                    float load=bend.Step(dt,speed,turn,slide,now.Recovery192,false);
                    // 6-degree prescribed roll. Equal base mask on both passes.
                    float body=kind=="chain"&&t<4?6*Mathf.Abs(Mathf.Sin(t*Mathf.PI)):
                           kind=="contact"&&t<1.45f?6*Mathf.Abs(Mathf.Sin(t*14f))*Mathf.Exp(-2*t):
                           kind=="apex"&&t<1?6*Mathf.Sin(t*Mathf.PI):0;
                    float edge=kind=="chain"||kind=="apex"?.95f:0;
                    float x=body*.1f*(1f-.55f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.38f,.95f,edge)));
                    float y=x*(1f-.38f*load);
                    if(!(x>=0&&x<=1&&y>=0&&y<=1) || (t>5.5f && (x!=0||y!=0)))throw new Exception("out of bounds");
                    s.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2:F6},{3:F7},{4:F7},{5:F7}\n",hz,kind,t,x,y,.38f*load);
                }
            }
        }
        return s.ToString().Replace("\r\n","\n");
    }
}
"@
Add-Type -TypeDefinition $code -ReferencedAssemblies @($dll,"$PSHOME/ref/netstandard.dll","$PSHOME/ref/System.Runtime.dll") -CompilerOptions '/optimize','/warn:0'
[IO.File]::WriteAllText([IO.Path]::GetFullPath($Output),[TestComfort192]::Run(),[Text.UTF8Encoding]::new($false))
