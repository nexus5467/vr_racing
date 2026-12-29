param(
  [string]$SourceFile = (Join-Path $PSScriptRoot '../../../../Assets/NEW_R10/Runtime/R164Convoy.cs'),
  [string]$AssetRoot = 'VR_Racing_R14_Playtest/Assets/NEW_R10',
  [string]$TrackRoot = (Join-Path $PSScriptRoot '../../QA/OldTracks'),
  [string]$Match = 'Tour189*',
  [switch]$TraceAi,
  [switch]$ChecksOnly
)
$ErrorActionPreference='Stop'

$code=python -X utf8 "$PSScriptRoot/extract190.py" $SourceFile $AssetRoot | Out-String
if($LASTEXITCODE -ne 0){throw 'Extraction failed'}
$ns='Offline190_'+[Guid]::NewGuid().ToString('N')
$code=$code.Replace('namespace Offline190 {',"namespace $ns {")
$class = Add-Type -TypeDefinition $code -CompilerOptions '/optimize','/warn:0' -PassThru |
    Where-Object Name -eq 'R162Rivals' | Select-Object -First 1
$class::Load((Resolve-Path -LiteralPath (Join-Path $AssetRoot 'Resources/R164Line.bytes')).Path)
$class::new().Checks()
if(-not $ChecksOnly) {
  $tracks=Get-ChildItem -LiteralPath $TrackRoot -Filter ($Match+'_track.csv')
  if(-not $tracks){throw 'No matching track traces'}
  $totals=[ordered]@{}
  $peak=0.0
  foreach($track in $tracks) {
    $row=$class::new().Run($track.FullName,$TraceAi)
    $row
    foreach($field in 'drift','bends','defense','gains','driven','stop','lost','linked','missedDrive','flank','lift') {
      if($row -notmatch " $field=([0-9./]+)"){continue}
      $parts=$Matches[1].Split('/')
      if($field -eq 'gains'){
        $peak=[Math]::Max($peak,[double]$parts[-1])
        $parts=$parts[0..($parts.Count-2)]
      }
      if(!$totals.Contains($field)){$totals[$field]=[int[]]::new($parts.Count)}
      for($i=0;$i -lt $parts.Count;$i++){$totals[$field][$i]+=[int]$parts[$i]}
    }
  }
  $summary=foreach($field in $totals.Keys){"$field="+($totals[$field] -join '/')}
  "total=$($tracks.Count) $($summary -join ' ') peak=$peak"
}
