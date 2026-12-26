param([switch]$Features)
$ErrorActionPreference = "Stop"
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /nowarn:0649 /optimize+ /platform:x64 /r:System.Web.Extensions.dll /resource:..\..\src\model.tsv,model.tsv /resource:..\..\src\form.tsv,form.tsv Build.cs ..\..\src\Core.cs ..\..\src\Prediction.cs ..\..\src\Laning.cs
    if ($LASTEXITCODE -ne 0) {throw "Study compilation failed"}
    $samples = @(Get-ChildItem -File -Filter "??-??-??.bin" | Sort-Object Name | Select-Object -ExpandProperty Name)
    if (!$samples.Count -or !($samples -like '22-*.bin')) {throw "Prepare history and December 22 files first"}
    if ($Features) {
        & .\Build.exe $samples
        if ($LASTEXITCODE -ne 0) {throw "Feature generation failed"}
    } else {
        & .\Build.exe --audit $samples
        if ($LASTEXITCODE -ne 0) {throw "Audit failed"}
        python evaluate.py --audit-only
        if ($LASTEXITCODE -ne 0) {throw "Evaluation failed"}
    }
} finally { Pop-Location }
