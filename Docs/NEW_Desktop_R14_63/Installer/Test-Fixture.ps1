# NEW RC1. Two small fake payloads only. Neither includes or starts the game.
[CmdletBinding()]
param(
 [string] $Compiler=(Join-Path $PSScriptRoot 'Toolchain/IS7/ISCC.exe'),
 [string] $Scratch=(Join-Path $PSScriptRoot 'Fixture')
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$token='QA'+[Guid]::NewGuid().ToString('N').Substring(0,12).ToUpperInvariant()
$base=Join-Path ([IO.Path]::GetFullPath($Scratch)) $token
$trash=@{}
$dirs=@()
if(Test-Path -LiteralPath $base){throw 'New fixture ID required'}
foreach($version in 'Before','After'){
 $src=Join-Path $base $version
 $dir=Join-Path $src 'VRRacing_Data\Managed'
 [void][IO.Directory]::CreateDirectory($dir)
 $dirs+=@($dir,[IO.Path]::GetDirectoryName($dir),$src)
 foreach($rel in 'VRRacing.exe','VRRacing_Data\Managed\Assembly-CSharp.dll','CREDITS.txt','快速上手.txt'){
  $p=Join-Path $src $rel
  [IO.File]::WriteAllText($p,"Fake QA only | $token | $rel | $version")
  $trash[$p]=(Get-FileHash -LiteralPath $p).Hash
 }
 $exe=Join-Path $base ($version+'.exe')
 & (Join-Path $PSScriptRoot 'Build-Setup.ps1') -Source $src -Output $exe -Compiler $Compiler -Scratch $base -FixtureToken $token
 $trash[$exe]=(Get-FileHash -LiteralPath $exe).Hash
}
$test=@{
 Source=(Join-Path $base 'Before')
 Package=(Join-Path $base 'Before.exe')
 UpgradeFixtureSource=(Join-Path $base 'After')
 UpgradeFixturePackage=(Join-Path $base 'After.exe')
 Scratch=$base
 FixtureToken=$token
}
& (Join-Path $PSScriptRoot 'Test-Setup.ps1') @test
$reading=Join-Path $base 'Install203.json'
$report=Get-Content -LiteralPath $reading -Raw|ConvertFrom-Json
if(!$report.fixture -or $report.status -ne 'PASS' -or $report.exitCodes.upgrade -ne 0){throw 'Fixture incomplete'}
function Assert-Fixture([string]$path){
 if(![IO.Path]::GetFullPath($path).StartsWith($base+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Outside QA folder'}
 $p=$path
 while($p){
  if((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked path'}
  $p=[IO.Path]::GetDirectoryName($p)
 }
}
$bytes=0L
foreach($entry in $trash.GetEnumerator()){
 Assert-Fixture $entry.Key
 if((Get-FileHash -LiteralPath $entry.Key).Hash -ne $entry.Value){throw 'QA payload changed'}
 $bytes+=(Get-Item -LiteralPath $entry.Key).Length
}
foreach($p in $trash.Keys){Remove-Item -LiteralPath $p}
foreach($dir in $dirs){Assert-Fixture $dir;[IO.Directory]::Delete($dir,$false)}
$report|Add-Member -NotePropertyName clearedFakeFiles -NotePropertyValue $trash.Count
$report|Add-Member -NotePropertyName clearedBytes -NotePropertyValue $bytes
$report|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $Scratch 'Install203.json') -Encoding utf8
