param(
 [Parameter(Mandatory=$true)][string]$Game,
 [string]$Roslyn='C:/Program Files/Tuanjie/Hub/Editor/2022.3.62t20/Editor/Data/DotNetSdkRoslyn'
)
$ErrorActionPreference='Stop'
$Game=(Resolve-Path -LiteralPath $Game).Path
$opts=Get-ChildItem "$Game/Library/Bee/artifacts" -Filter 'Assembly-CSharp.rsp' -Recurse |
    Where-Object { $_.Directory.Name -like '*E.dag' } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (!$opts) { throw 'Need the editor Assembly-CSharp.rsp.' }
$lines=Get-Content $opts.FullName
Add-Type -Path "$Roslyn/Microsoft.CodeAnalysis.dll"
Add-Type -Path "$Roslyn/Microsoft.CodeAnalysis.CSharp.dll"
$trees=[System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
$refs=[System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$symbols=[System.Collections.Generic.List[string]]::new()
foreach($l in $lines){
    if($l -match '^-define:(.+)$'){$symbols.Add($Matches[1])}
    if($l -match '^-r:"(.+)"$'){
        $path=[System.IO.Path]::GetFullPath($Matches[1],$Game)
        $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path))
    }
}
$parse=[Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::CSharp9).WithPreprocessorSymbols($symbols)
foreach($l in $lines){
    if($l -notmatch '^"(.+.cs)"$'){continue}
    $path=[System.IO.Path]::GetFullPath($Matches[1],$Game)
    $tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([System.IO.File]::ReadAllText($path),$parse,$path)
    $trees.Add($tree)
    if($path -match '\\(R10Cluster|R11Cabins|R11Heritage|R177Dial).cs$'){
        $d=@($tree.GetDiagnostics())
        Write-Output "$([System.IO.Path]::GetFileName($path)) syntax diagnostics $($d.Count)"
    }
}
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$options=$options.WithAllowUnsafe($true)
$comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create("Assembly-CSharp",$trees,$refs,$options)
$allErrors=@($comp.GetDiagnostics() | Where-Object { $_.Severity -eq 'Error' })
$allErrors | Select-Object -First 10 | ForEach-Object {$_.ToString()}
Write-Output "Roslyn editor response file, no disk emission, $($trees.Count) source files, $($refs.Count) references, $($allErrors.Count) errors."
if($allErrors.Count -gt 0){throw "Compilation diagnostics present."}
