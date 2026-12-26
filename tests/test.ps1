$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Join-Path $PSScriptRoot '..\src')
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /optimize+ /codepage:65001 /r:System.Web.Extensions.dll /resource:heroes.tsv,heroes.tsv /resource:model.tsv,model.tsv /resource:form.tsv,form.tsv /out:..\tests\Checks.exe Core.cs Setup.cs SteamTrust.cs Laning.cs Prediction.cs Detect.cs Feeds.cs ..\tests\Checks.cs
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
    & .\..\tests\Checks.exe
    if ($LASTEXITCODE -ne 0) { throw 'Test failure' }
} finally { Pop-Location }
