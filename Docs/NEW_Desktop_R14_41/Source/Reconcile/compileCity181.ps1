param([Parameter(Mandatory=$true)][string]$Assets)
$ErrorActionPreference='Stop'
$source=Join-Path "$PSScriptRoot\.." 'Assets\NEW_R10\Runtime\R172City.cs'
if(!(Test-Path -LiteralPath $source)){$source=Join-Path $Assets 'NEW_R10\Runtime\R172City.cs'}
$project=Split-Path -Parent $Assets
$response=Get-ChildItem "$project\Library\Bee" -Recurse -Filter 'Assembly-CSharp.rsp' | Select-Object -First 1
[Microsoft.CodeAnalysis.MetadataReference[]]$refs=@(
 foreach($line in (Get-Content -LiteralPath $response.FullName)){
  if($line -match '^-r:"(.*?/(?:UnityEngine.CoreModule|netstandard|mscorlib|UnityEngine|System.Runtime)\.dll)"$' -and (Test-Path -LiteralPath $Matches[1])){
   [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($Matches[1])
  }
 }
 [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$project\Library\ScriptAssemblies\Assembly-CSharp.dll")
)
[Microsoft.CodeAnalysis.SyntaxTree[]]$src=@([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText((Get-Content -LiteralPath $source -Raw)))
$config=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$compile=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('R179WorldCheck',$src,$refs,$config)
$memory=[System.IO.MemoryStream]::new()
try {
 $output=$compile.Emit($memory)
 $output.Diagnostics | ForEach-Object {$_.ToString()}
 if(!$output.Success){throw 'Roslyn check failed'}
 "PASS R172City in-memory compile $($memory.Length) bytes"
} finally {$memory.Dispose()}
