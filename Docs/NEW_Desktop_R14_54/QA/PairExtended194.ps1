$ErrorActionPreference='Stop'
$homeQA=$PSScriptRoot
$root=[IO.Path]::GetFullPath((Join-Path $homeQA '../..'))
$journal="$homeQA/Paired194.txt"
function Add-TrialRecord([string]$note){((Get-Date).ToString('o')+' '+$note)|Add-Content -LiteralPath $journal -Encoding utf8}
$seq=0
try{
 foreach($choice in 'QHDHz90High','QHDHz90Ultra','QHDHz120High','QHDHz120Ultra','QHDHz144High','QHDHz144Ultra','UHDHz90Ultra'){
  foreach($version in 'R14.53','R14.54'){
   $seq++
   $ref=$version -eq 'R14.53'
   $qa=if($ref){"$homeQA/Control194"}else{$homeQA}
   $exe=if($ref){"$root/Control/Bench/Perf.exe"}else{"$root/Bench/Perf.exe"}
   $exe=(Get-Item -LiteralPath $exe).FullName
   $tier=if($choice.Contains('High')){2}else{3}
   $limit=[int]([regex]::Match($choice,"Hz(\d+)").Groups[1].Value)
   $label="Real194$($choice)NightPark"
   $log="$qa/$label.log"
   foreach($path in 'routeL.csv','right.csv'){if((Get-FileHash "$qa/$path").Hash -ne (Get-FileHash "$homeQA/$path").Hash){throw "route $path"}}
   if(Test-Path -LiteralPath $log){
    if((Test-Path -LiteralPath "$qa/$label.csv") -and (Select-String -Path $log -Pattern '^ROUND BENCH done=True driver=real-time') -and (Select-String -Path $journal -SimpleMatch "$seq $version $label exit=0 R194 COMPLETE")){Add-TrialRecord "already complete $seq $version $label";continue}
    throw "partial $version $label"
   }
   if(Get-Process -Name Tuanjie,VRRacing,Perf -ErrorAction SilentlyContinue){throw "busy"}
   Add-TrialRecord "starting $seq $version $label"
   $opts="-force-d3d11 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile ""$log"" -r160probe ""$qa"" $label $tier -r167car 0 -raceFps $limit"
   if(!$ref -and $limit -gt 90 -and $choice -ne 'QHDHz120High'){$opts+=" -raceDefaultJobs"}
   "$label $opts"|Add-Content -LiteralPath "$qa/Args194.txt" -Encoding utf8
   $proc=Start-Process -FilePath $exe -ArgumentList $opts -WindowStyle Hidden -WorkingDirectory (Split-Path -Parent $exe) -PassThru
   $clock=[System.Diagnostics.Stopwatch]::StartNew()
   while(!$proc.WaitForExit(12000)){
    $problem=$clock.Elapsed.TotalSeconds -gt 930
    if(Test-Path $log){$problem=$problem -or (Select-String -LiteralPath $log -Pattern '^FAIL |^BLOCK |Exception:|Shader error' -Quiet)}
    if($problem){if(!$proc.HasExited -and $proc.Path -eq $exe){Stop-Process -InputObject $proc;$proc.WaitForExit()};throw "failure $seq $version $label"}
   }
   $t=(Select-String -Path $log -Pattern '^R194 COMPLETE').Line
   Add-TrialRecord "$seq $version $label exit=$($proc.ExitCode) $t"
   if($proc.ExitCode -or !$t -or $t -notmatch 'duplicates=0 sizeMismatch=0' -or $t -notmatch 'mismatch=0 ' -or $t -notmatch 'splits=7 finished=8 park=True' -or !(Select-String -Path $log -Pattern '^ROUND BENCH done=True driver=real-time') -or (Select-String -Path $log -Pattern '^FAIL |^BLOCK |Exception:|Shader error')){throw "verify manually $version $label"}
   Start-Sleep -Seconds 4
  }
 }
 Add-TrialRecord "recheck complete"
}catch{Add-TrialRecord $_.Exception.Message;throw}
