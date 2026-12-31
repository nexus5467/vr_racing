# NEW V1.0 RC1. Use PowerShell 7. Never collect a live Unity project or symbol tree.
[CmdletBinding()]
param(
 [string] $Source=(Join-Path $PSScriptRoot '../VRwork/R14/DeliveryCheck/NEW_R14_63_Windows'),
 [string] $Output=(Join-Path $PSScriptRoot '../VR_Art/NEW_R14_63_Setup.exe'),
 [string] $Compiler=(Join-Path $PSScriptRoot 'Toolchain/IS7/ISCC.exe'),
 [string] $Scratch=(Join-Path $PSScriptRoot 'Build'),
 [string] $FixtureToken=''
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$tool=Get-Item -LiteralPath $Compiler
if ((Get-FileHash -LiteralPath $tool.FullName).Hash -ne 'E0F9F1DC32032650C6629F6DEE41EB6D20BA140E4E3C07C25D8A24F9BA781644') {throw "ISCC version mismatch. Use official Inno Setup 7.1.1 x64."}
$sig=Get-AuthenticodeSignature -LiteralPath $tool.FullName
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notlike 'CN=Pyrsys B.V.,*'){throw 'Invalid ISCC signature'}
$sourceDir=(Get-Item -LiteralPath $Source).FullName
$exe=[IO.Path]::GetFullPath($Output,$PWD.Path)
$target=[IO.Path]::GetDirectoryName($exe)
$name=[IO.Path]::GetFileNameWithoutExtension($exe)
$base=[IO.Path]::GetFullPath($Scratch,$PWD.Path)
$work=Join-Path $base ('Recipe-'+[Guid]::NewGuid().ToString('N'))
$fixture=$FixtureToken.Length -gt 0
if ($fixture -and $FixtureToken -cnotmatch '^QA[0-9A-F]{12}$'){throw "Bad fixture ID"}
if ((Test-Path -LiteralPath $exe) -or [IO.Path]::GetExtension($exe) -ne '.exe' -or $name -notmatch '^[a-zA-Z0-9_.-]+$'){throw "Choose a new .exe output path"}
if($target -eq $sourceDir -or $base -eq $sourceDir){throw 'Build paths must be outside the payload'}
foreach($p in $sourceDir,$target,$base){
 if($p -match '[{}";#]' -or $p -notmatch '^[A-Za-z]:\\'){throw "Use local plain directories"}
 if($p -ne $sourceDir -and $p.StartsWith($sourceDir+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Build paths must be outside the payload'}
}
[void][IO.Directory]::CreateDirectory($work)
[void][IO.Directory]::CreateDirectory($target)
foreach($p in $sourceDir,$target,$work){
 $entry=Get-Item -LiteralPath $p
 while($entry){if($entry.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Refusing a linked path'};$entry=$entry.Parent}
}
$inventory=@(Get-ChildItem -LiteralPath $sourceDir -Force -Recurse|Sort-Object FullName)
if($inventory | Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}){throw 'Linked item in payload'}
$files=@($inventory|Where-Object {!$_.PSIsContainer})
$relative=@($files|ForEach-Object {[IO.Path]::GetRelativePath($sourceDir,$_.FullName)})
foreach($item in 'VRRacing.exe','快速上手.txt','CREDITS.txt','VRRacing_Data\Managed\Assembly-CSharp.dll'){
 if ($relative -cnotcontains $item){throw "Missing $item"}
}
if(!$fixture){
 if($files.Count -ne 201 -or $relative -cnotcontains 'TuanjiePlayer.dll'){throw 'Incomplete RC1 Windows package'}
 if($relative|Where-Object {$_ -match '(\.pdb|\.log|\.zip)$|_DoNotShip|Probe\.cs|Clock[0-9]+\.dll|^Maintenance\\'}){throw 'Unexpected debug or nested payload'}
}
$identity='VRRacingHarbor2026'
$desk='{userdesktop}\VR Racing'
$start='{userprograms}\VR Racing'
if ($fixture){
 $identity+='_'+$FixtureToken
 $desk=Join-Path $base 'Buttons\Desktop\VR Racing'
 $start=Join-Path $base 'Buttons\Programs\VR Racing'
}
$state='Software\VRRacingHarbor\Installation_'+$identity
$def=[Collections.Generic.List[string]]::new()
$def.Add('#define Identity "'+$identity+'"')
$def.Add('#define StateKey "'+$state+'"')
$def.Add('#define StartLink "'+$start+'"')
$def.Add('#define DeskLink "'+$desk+'"')
$def.Add('#define OutputFolder "'+$target+'"')
$def.Add('#define PackageName "'+$name+'"')
$manifest=[Collections.Generic.List[string]]::new()
$manifest.Add('[Payload]')
$payload=[Collections.Generic.List[string]]::new()
$verify=[Collections.Generic.List[string]]::new()
$folders=[Collections.Generic.List[string]]::new()
foreach($f in $files){
 $rel=[IO.Path]::GetRelativePath($sourceDir,$f.FullName)
 if($rel -match '[{}"'';#=\[\]\r\n]' -or $rel.Contains('..') -or $rel.StartsWith('\')){throw "Unsupported payload path $rel"}
 $hash=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash
 $to=[IO.Path]::GetDirectoryName($rel)
 if($to){$to='\'+$to}
 $payload.Add('Source: "'+$f.FullName+'"; DestDir: "{app}'+$to+'"; Flags: ignoreversion uninsneveruninstall')
 $verify.Add("InspectFile('"+$rel+"','"+$hash+"');")
 $manifest.Add($rel+'='+$hash)
}
foreach($dir in ($inventory|Where-Object {$_.PSIsContainer}|Sort-Object {$_.FullName.Length} -Descending)){
 $rel=[IO.Path]::GetRelativePath($sourceDir,$dir.FullName)
 if($rel -match '[{}"'';#=\[\]\r\n]' -or $rel.Contains('..')){throw 'Unexpected folder name'}
 $folders.Add("EmptyChild('"+$rel+"');")
}
function Write-RecipeFile([string]$Leaf,[string[]]$Rows){
 [IO.File]::WriteAllLines((Join-Path $work $Leaf),$Rows,[Text.UTF8Encoding]::new($true))
}
$list=Join-Path $work 'VRRacing.files'
[IO.File]::WriteAllLines($list,$manifest,[Text.Encoding]::Unicode)
$def.Add('#define ListHash "'+(Get-FileHash -LiteralPath $list).Hash+'"')
if($fixture){$def.Add('#define Fixture 1')}
Write-RecipeFile 'payload.isi' $payload
Write-RecipeFile 'inventory.isi' $verify
Write-RecipeFile 'folders.isi' $folders
Write-RecipeFile 'package-info.isi' $def
$iss=Join-Path $work 'VRSetup.iss'
$recipe=Join-Path $PSScriptRoot 'VRSetup.iss'
if(!(Test-Path -LiteralPath $recipe)){$recipe+='.txt'}
[IO.File]::WriteAllText($iss,[IO.File]::ReadAllText($recipe),[Text.UTF8Encoding]::new($true))
$log=Join-Path $work 'compile.log'
& $tool.FullName '--quiet' $iss *> $log
if($LASTEXITCODE -or !(Test-Path -LiteralPath $exe)){
 Get-Content -LiteralPath $log -Tail 15
 throw "Installer compiler failed, check compile.log"
}
$info=Get-Item -LiteralPath $exe
$result=[ordered]@{
 appId=$identity
 fixture=$fixture
 payloadFiles=$files.Count
 payloadBytes=($files|Measure-Object Length -Sum).Sum
 packageBytes=$info.Length
 sha256=(Get-FileHash -LiteralPath $exe).Hash
 manifest=(Get-FileHash -LiteralPath $list).Hash
 compiler='Inno Setup 7.1.1 x64'
}
$result|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $base ($name+'.json')) -Encoding utf8
$result|ConvertTo-Json
