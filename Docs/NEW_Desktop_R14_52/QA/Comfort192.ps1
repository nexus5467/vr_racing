param([Parameter(Mandatory=$true)][string]$Managed,[string]$Output=(Join-Path $PSScriptRoot '../Reports/Comfort192.csv'))
$ErrorActionPreference='Stop'
$dll=(Get-Item -LiteralPath (Join-Path $Managed 'UnityEngine.CoreModule.dll')).FullName
Add-Type -Path $dll
$before=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Comfort191.txt')).Replace('struct Transients191','struct Previous')
$after=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Comfort192.txt')).Replace('struct Transients191','struct Latest')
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
            foreach(string kind in new[]{"chain","contact","braking"}){
                var prev = new Previous();
                var now = new Latest();
                float dt=1f/hz;
                for(int n=0;n<6*hz;n++){
                    float t=n*dt;
                    bool slide=kind=="chain" && t<4 && t%1f<.74f;
                    bool hit=kind=="contact" && t<.48f && t%.11f<.04f;
                    float pedal=kind=="braking" && (t<.65f || t>1f && t<1.46f)?1:0;
                    float speed=slide?37:32;
                    float x=prev.Step(dt,speed,pedal,hit,slide,slide?.79f:0);
                    float y=now.Step(dt,speed,pedal,hit,slide,slide?.79f:0);
                    if(!(x>=0&&x<=1&&y>=0&&y<=1) || (t>5.5f && (x!=0||y!=0)))throw new Exception("out of bounds");
                    s.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"{0},{1},{2:F6},{3:F7},{4:F7},{5:F7}\n",hz,kind,t,x,y,now.Recovery192);
                }
            }
        }
        return s.ToString().Replace("\r\n","\n");
    }
}
"@
Add-Type -TypeDefinition $code -ReferencedAssemblies @($dll,"$PSHOME/ref/netstandard.dll","$PSHOME/ref/System.Runtime.dll") -CompilerOptions '/optimize','/warn:0'
[IO.File]::WriteAllText([IO.Path]::GetFullPath($Output),[TestComfort192]::Run(),[Text.UTF8Encoding]::new($false))
