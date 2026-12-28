param(
  [string]$SourceFile = (Join-Path $PSScriptRoot '../../../../Assets/NEW_R10/Runtime/R164Convoy.cs'),
  [string]$AssetRoot = 'VR_Racing_R14_Playtest/Assets/NEW_R10',
  [string]$TrackRoot = (Join-Path $PSScriptRoot '../../../R14_47/VRwork/R14'),
  [string]$Match = 'Tour187*',
  [switch]$TraceAi,
  [switch]$FirstPass,
  [switch]$ChecksOnly
)
$ErrorActionPreference='Stop'
$version=if($FirstPass){'early'}else{'current'}
$code=python -X utf8 "$PSScriptRoot/extract188.py" $SourceFile $AssetRoot $version | Out-String
if($LASTEXITCODE -ne 0){throw 'Extraction failed'}
$ns='Offline188_'+$version+(Get-FileHash -LiteralPath $SourceFile -Algorithm SHA256).Hash.Substring(0,12)
$code=$code.Replace('namespace Offline188 {',"namespace $ns {")
$class = Add-Type -TypeDefinition $code -CompilerOptions '/optimize','/warn:0' -PassThru |
    Where-Object Name -eq 'R162Rivals' | Select-Object -First 1
$class::Load((Resolve-Path -LiteralPath (Join-Path $AssetRoot 'Resources/R164Line.bytes')).Path)
$class::new().Checks()
if(-not $ChecksOnly) {
  $tracks=Get-ChildItem -LiteralPath $TrackRoot -Filter ($Match+'_track.csv')
  if(-not $tracks){throw 'No matching track traces'}
  foreach($track in $tracks){$class::new().Run($track.FullName,$TraceAi)}
}
