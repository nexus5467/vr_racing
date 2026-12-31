# NEW V1.0 RC1. PowerShell 7 x64. Tests real Inno install/repair/uninstall in a private folder.
[CmdletBinding()]
param(
 [string] $Source=(Join-Path $PSScriptRoot '../VRwork/R14/DeliveryCheck/NEW_R14_63_Windows'),
 [string] $Package=(Join-Path $PSScriptRoot '../VR_Art/NEW_R14_63_Setup.exe'),
 [string] $Scratch=(Join-Path $PSScriptRoot 'Build'),
 [string] $FixtureToken='',
 [string] $UpgradeFixtureSource='',
 [string] $UpgradeFixturePackage=''
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
if (![Environment]::Is64BitProcess){throw 'Use a 64-bit PowerShell 7 console'}
if ($FixtureToken -and $FixtureToken -cnotmatch '^QA[0-9A-F]{12}$'){throw 'Bad fixture ID'}
$fixture=$FixtureToken.Length -gt 0
if($UpgradeFixtureSource -or $UpgradeFixturePackage){
 if(!$fixture -or !$UpgradeFixtureSource -or !$UpgradeFixturePackage){throw 'Two-package QA requires a fixture token, package and source'}
}
$id='VRRacingHarbor2026'
if($fixture){$id+='_'+$FixtureToken}
$base=(Get-Item -LiteralPath $Scratch).FullName
$exe=Get-Item -LiteralPath $Package
$src=(Get-Item -LiteralPath $Source).FullName
$meta=Get-Content -Raw -LiteralPath (Join-Path $base ($exe.BaseName+'.json'))|ConvertFrom-Json
if (($meta.appId -cne $id) -or ($meta.fixture -ne $fixture) -or ((Get-FileHash -LiteralPath $exe.FullName).Hash -ne $meta.sha256)){throw 'Build metadata or package mismatch'}
$arp='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\'+$id+'_is1'
$state='HKCU:\Software\VRRacingHarbor\Installation_'+$id
function Assert-NotRegistered {
 if((Test-Path -LiteralPath $arp) -or (Test-Path -LiteralPath $state)){
  throw 'Stop. Existing player installation detected. Use a clean test account.'
 }
}
function Assert-Plain([string]$path){
 $p=[IO.Path]::GetFullPath($path)
 if($p -notmatch '^[a-zA-Z]:\\'){throw 'Local drive required'}
 while($p){
  if((Test-Path -LiteralPath $p) -and ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Unexpected link'}
  $p=[IO.Path]::GetDirectoryName($p)
 }
}
function Assert-Under([string]$parent,[string]$path){
 Assert-Plain $path
 if(![IO.Path]::GetFullPath($path).StartsWith($parent+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Outside test directory'}
}
Assert-NotRegistered
if(!$fixture -and (Get-Process -Name VRRacing -ErrorAction SilentlyContinue)){throw 'Another game is in progress'}
Assert-Plain $base
Assert-Plain $src
Assert-Plain $exe.FullName
$runId=[Guid]::NewGuid().ToString('N')
$root=Join-Path $base ('Check-'+$runId)
[void](New-Item -Path $root -ItemType Directory)
$dest=Join-Path $root '港湾 试装'
$untouched=Join-Path $root '车主资料'
$buttons=Join-Path $base 'Buttons'
$links=@((Join-Path $buttons 'Desktop\VR Racing.lnk'),(Join-Path $buttons 'Programs\VR Racing.lnk'))
if($fixture){
 foreach($link in $links){
  Assert-Under $buttons $link
  if(Test-Path -LiteralPath $link){throw 'Fixture link exists'}
  [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($link))
 }
}
$checks=[ordered]@{}
function Invoke-Package([string]$label,[string]$folder,[bool]$reject=$false,[string]$uninstaller=''){
 Assert-Under $root $folder
 $arguments='/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG="'+(Join-Path $root ($label+'.log'))+'"'
 $path=$exe.FullName
 if($uninstaller){
  Assert-Under $dest $uninstaller
  $path=$uninstaller
 }else{
  $arguments+=' /DIR="'+$folder+'"'
  if($fixture){$arguments+=' /TASKS="desktopicon,startmenuicon"'}else{$arguments+=' /TASKS=""'}
 }
 $result=Start-Process -FilePath $path -ArgumentList $arguments -Wait -WindowStyle Hidden -PassThru
 $checks[$label]=$result.ExitCode
 if($reject){
   if($result.ExitCode -ne 7){throw "Expected PrepareToInstall rejection (7), got $($result.ExitCode) for $label"}
 }elseif($result.ExitCode){throw "Failed step $label. Exit $($result.ExitCode)."}
}
# The hidden benchmark player has no .NET MainWindowHandle. Only ask
# windows owned by the exact child player to close, never the active desktop.
function Request-PlayerExit203([Diagnostics.Process]$Child,[string]$Expected){
 if($Child.HasExited -or $Child.Path -cne $Expected){return}
 if($Child.CloseMainWindow()){return}
 if(!('VRPlayerClose203' -as [type])){
  Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class VRPlayerClose203 {
 delegate bool Visit(IntPtr hwnd, IntPtr lParam);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr data);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int max);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
 public static void Ask(uint child) {
  EnumWindows(delegate(IntPtr hwnd, IntPtr unused) {
   uint pid;GetWindowThreadProcessId(hwnd,out pid);
   if(pid!=child)return true;
   var name=new StringBuilder(128);GetClassName(hwnd,name,name.Capacity);
   var type=name.ToString();
   if(type=="UnityWndClass"||type=="TuanjieWndClass")
    PostMessage(hwnd,0x10,IntPtr.Zero,IntPtr.Zero);
   return true;
  }, IntPtr.Zero);
 }
}
'@
 }
 if(!$Child.HasExited -and $Child.Path -ceq $Expected){[VRPlayerClose203]::Ask([uint32]$Child.Id)}
}

function Test-InstalledPlayer {
 if($fixture){throw 'Synthetic payloads cannot be launched'}
 if(Get-Process -Name VRRacing -ErrorAction SilentlyContinue){throw 'Another game is in progress'}
 $player=(Get-Item -LiteralPath (Join-Path $dest 'VRRacing.exe')).FullName
 Assert-Under $root $player
 Test-File $player $owned[$player]
 $log=Join-Path $root 'installed-player.log'
 if(Test-Path -LiteralPath $log){throw 'Existing launch log'}
 $argsPlayer='-force-d3d11 -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "'+$log+'"'
 $timer=[Diagnostics.Stopwatch]::StartNew()
 $proc=Start-Process -FilePath $player -WorkingDirectory $dest -ArgumentList $argsPlayer -WindowStyle Hidden -PassThru
 $ready=$false
 $forced=$false
 $errorPattern='Shader error|Exception\s*:|Fatal error|Crash!!!|Failed to initialize graphics|Failed to load Player'
 try{
  while(!$proc.HasExited -and $timer.Elapsed.TotalSeconds -lt 65){
   Start-Sleep -Milliseconds 500
   if(!(Test-Path -LiteralPath $log)){continue}
   try{
    $stream=[IO.File]::Open($log,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::ReadWrite)
    try{
     $reader=[IO.StreamReader]::new($stream)
     try{$data=$reader.ReadToEnd()}finally{$reader.Dispose()}
    }finally{$stream.Dispose()}
   }catch [IO.IOException]{continue}
   if($data -match $errorPattern){break}
   if($data -match 'R147 showroom ready exhibits=12\b' -and $data -match 'R195 menu ready\b'){
    $ready=$true
    break
   }
  }
  $timer.Stop()
  if($ready){Start-Sleep -Seconds 3}
  if($proc.HasExited){$ready=$false}
 }finally{
  if(!$proc.HasExited -and $proc.Path -eq $player){
   Request-PlayerExit203 $proc $player
   if(!$proc.WaitForExit(10000) -and $proc.Path -eq $player){
    Stop-Process -InputObject $proc
    $forced=$true
    [void]$proc.WaitForExit(5000)
   }
  }
 }
 if(!$proc.HasExited){throw 'Installed player still running. Do not uninstall.'}
 $text=if(Test-Path -LiteralPath $log){[IO.File]::ReadAllText($log)}else{''}
 $bad=[regex]::Matches($text,$errorPattern,'IgnoreCase').Count
 return [ordered]@{
  passed=($ready -and $bad -eq 0 -and !$forced -and $proc.ExitCode -eq 0)
  showroom12=($text -match 'R147 showroom ready exhibits=12\b')
  mainMenu=($text -match 'R195 menu ready\b')
  vulkanRT=($text -match 'R173 RT ready Vulkan')
  elapsedToReadyMs=$timer.ElapsedMilliseconds
  errors=$bad
  forcedClose=$forced
  exitCode=$proc.ExitCode
  gpuMode='D3D11 1280x720 desktop'
 }
}
function Test-File([string]$filename,[string]$hash){
 Assert-Plain $filename
 if((Get-FileHash -LiteralPath $filename).Hash -ne $hash){throw "Hash mismatch: $filename"}
}
$owned=@{}
foreach($file in Get-ChildItem -LiteralPath $src -File -Recurse -Force){
 Assert-Under $src $file.FullName
 $relative=[IO.Path]::GetRelativePath($src,$file.FullName)
 $owned[(Join-Path $dest $relative)]=(Get-FileHash -LiteralPath $file.FullName).Hash
}
if($owned.Count -ne $meta.payloadFiles){throw 'Source count differs from build metadata'}
function Test-Owned {
 foreach($entry in $owned.GetEnumerator()){Test-File $entry.Key $entry.Value}
 Test-File (Join-Path $dest 'Maintenance\VRRacing.files') $meta.manifest
 if((Get-ItemProperty -LiteralPath $state -Name 'Directory').Directory -ne $dest){throw 'Missing per-user registration'}
 if((Get-ItemProperty -LiteralPath $arp -Name DisplayName).DisplayName -ne 'VR Racing 1.0 RC1'){throw 'Missing Apps registration'}
}
$markers=@{}
function New-Marker([string]$path){
 Assert-Under $root $path
 [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
 if(Test-Path -LiteralPath $path){throw 'Marker path occupied'}
 [IO.File]::WriteAllText($path,$runId)
 $markers[$path]=(Get-FileHash -LiteralPath $path).Hash
}
function Test-Markers{
 foreach($entry in $markers.GetEnumerator()){Test-File $entry.Key $entry.Value}
}
New-Marker (Join-Path $untouched 'VRRacing.exe')
Invoke-Package 'reject-unknown' $untouched $true
Test-Markers
Assert-NotRegistered
if(@(Get-ChildItem -LiteralPath $untouched -Force).Count -ne 1){throw 'Unknown folder changed'}
Invoke-Package 'install' $dest
Test-Owned
$launch=$null
if(!$fixture){$launch=Test-InstalledPlayer}
if($fixture){
 $wsh=New-Object -ComObject WScript.Shell
 foreach($link in $links){
  if(!(Test-Path -LiteralPath $link -PathType Leaf) -or $wsh.CreateShortcut($link).TargetPath -ne (Join-Path $dest 'VRRacing.exe')){throw "Incorrect shortcut: $link"}
 }
}
foreach($name in 'Career\slot-1\driver.json','VRRacing_Data\career-save.json','Settings\devices.ini','玩家笔记.txt'){
 New-Marker (Join-Path $dest $name)
}
Invoke-Package 'repair' $dest
Test-Owned
Test-Markers
$originalHash=$meta.sha256
if($UpgradeFixturePackage){
 $exe=Get-Item -LiteralPath $UpgradeFixturePackage
 $src=(Get-Item -LiteralPath $UpgradeFixtureSource).FullName
 Assert-Under $base $exe.FullName
 Assert-Under $base $src
 $meta=Get-Content -Raw -LiteralPath (Join-Path $base ($exe.BaseName+'.json'))|ConvertFrom-Json
 if (($meta.appId -cne $id) -or !$meta.fixture -or ((Get-FileHash -LiteralPath $exe.FullName).Hash -ne $meta.sha256)){throw 'Upgrade fixture must belong to same QA identity'}
 $oldHash=$owned[(Join-Path $dest 'VRRacing.exe')]
 $owned=@{}
 foreach($file in Get-ChildItem -LiteralPath $src -File -Recurse -Force){
  Assert-Under $src $file.FullName
  $relative=[IO.Path]::GetRelativePath($src,$file.FullName)
  $owned[(Join-Path $dest $relative)]=(Get-FileHash -LiteralPath $file.FullName).Hash
 }
 if($owned.Count -ne $meta.payloadFiles -or $owned[(Join-Path $dest 'VRRacing.exe')] -eq $oldHash){throw 'Upgrade fixture must exercise an actual update'}
 Invoke-Package 'upgrade' $dest
 Test-Owned
 Test-Markers
}
$modified=Join-Path $dest 'CREDITS.txt'
[IO.File]::AppendAllText($modified,$runId)
$markers[$modified]=(Get-FileHash -LiteralPath $modified).Hash
Invoke-Package 'reject-modified' $dest $true
Test-Markers
$uninstallers=@(Get-ChildItem -LiteralPath (Join-Path $dest 'Maintenance') -Filter 'unins*.exe' -File)
if ($uninstallers.Count -ne 1){throw 'Expected exactly one uninstaller'}
$uninstaller=$uninstallers[0].FullName
if((Get-ItemProperty -LiteralPath $arp -Name UninstallString).UninstallString.Trim('"') -ne $uninstaller){throw 'Registered uninstall path mismatch'}
Invoke-Package 'uninstall' $dest $false $uninstaller
for($i=0;$i -lt 20 -and (Test-Path -LiteralPath $uninstaller);$i++){Start-Sleep -Milliseconds 250}
Assert-NotRegistered
Test-Markers
if($fixture){
 foreach($link in $links){if(Test-Path -LiteralPath $link){throw 'Fixture shortcut retained'}}
}
foreach($folder in $dest,$untouched){
 Assert-Under $root $folder
 foreach($file in Get-ChildItem -LiteralPath $folder -File -Recurse -Force){
  if(!$markers.ContainsKey($file.FullName)){throw "Unexpected file after uninstall: $($file.FullName)"}
 }
}
# Only synthetic marker files created in this GUID directory are removed, after hash checks.
foreach($entry in $markers.GetEnumerator()){
 Assert-Under $root $entry.Key
 Test-File $entry.Key $entry.Value
 Remove-Item -LiteralPath $entry.Key
}
foreach($folder in $dest,$untouched){
 foreach($dir in @(Get-ChildItem -LiteralPath $folder -Recurse -Force -Directory|Sort-Object {$_.FullName.Length} -Descending)){
  Assert-Under $root $dir.FullName
  [IO.Directory]::Delete($dir.FullName,$false)
 }
 Assert-Under $root $folder
 [IO.Directory]::Delete($folder,$false)
}
$report=[ordered]@{
 status=$(if ($fixture -or $launch.passed){'PASS'}else{'FAIL'})
 installedPlayer=$launch
 fixture=$fixture
 packageSHA256=$originalHash
 upgradeFixture=$(if ($UpgradeFixturePackage){$meta.sha256}else{$null})
 payloadFiles=$owned.Count
 payloadHashesMatchedTwice=$true
 chinesePathWithSpace=$true
 shortcuts=$(if($fixture){'Isolated desktop and Start menu targets verified, then removed'}else{'Silent release install, no shortcuts requested'})
 perUserWindowsUninstallEntry=$true
 registrationRemoved=$true
 preservedSyntheticFiles=4
 modifiedPackageFilePreserved=$true
 foreignFolderUntouched=$true
 exitCodes=$checks
}
$report |ConvertTo-Json|Set-Content -LiteralPath (Join-Path $base 'Install203.json') -Encoding utf8
$report |ConvertTo-Json
if ($report.status -ne 'PASS'){throw 'Installed game launch/close validation failed. Review installed-player.log.'}
