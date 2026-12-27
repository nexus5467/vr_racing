param([string]$ProjectRoot = 'VR_Racing_R14_Playtest')
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath $ProjectRoot).Path
$assets=(Resolve-Path -LiteralPath "$PSScriptRoot/../Assets").Path
$bee=Get-ChildItem -LiteralPath "$project/Library/Bee/artifacts" -Recurse -Filter Assembly-CSharp.rsp | Where-Object {$_.DirectoryName -match 'P\.dag$'} |Sort-Object -Property LastWriteTime -Descending|Select-Object -First 1
if(!$bee){throw 'Missing Windows Player response file'}
$editor='C:/Program Files/Tuanjie/Hub/Editor/2022.3.62t20/Editor/Data'
$entries=Get-Content -Encoding UTF8 -LiteralPath $bee.FullName
$compiled=0
$command=@('-out:"'+$PSScriptRoot+'/Stream.check.dll"')
foreach($entry in $entries) {
 if($entry -eq '"Assets/R162Probe.cs"'){continue}
 if($entry -match '^-((ref)?out):'){continue}
 if($entry -match '^"Assets/(.+\.cs)"$'){
   $file="$assets/$($Matches[1])"
   if(Test-Path -LiteralPath $file){$entry='"'+$file+'"';$compiled++}
 }
 $command+=$entry
}
if($compiled -ne 3){throw "Matched $compiled overlays, expected three"}
$path="$PSScriptRoot/Compile178.rsp"
Set-Content -Encoding UTF8 -LiteralPath $path -Value $command
Push-Location -LiteralPath $project
try{
 & "$editor/NetCoreRuntime/dotnet.exe" "$editor/DotNetSdkRoslyn/csc.dll" -noconfig "@$path" | Tee-Object -FilePath "$PSScriptRoot/Compile178.log" | Select-String 'error|warning CS(?!0618)' |Select-Object -First 20
 if($LASTEXITCODE -ne 0){throw "Compiler exited $LASTEXITCODE"}
 'CSharp Windows player compile passed with three overlays'
}finally{Pop-Location}
