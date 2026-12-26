$ErrorActionPreference = 'Stop'
$python = Join-Path $PSScriptRoot '.venv\Scripts\python.exe'
if (!(Test-Path -LiteralPath $python)) { $python = 'python' }
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    & $python -B addon.py
    if($LASTEXITCODE -ne 0){throw 'Reader build failed. See docs/GUIDE.md for requirements.'}
    $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $files = @('Laning.cs','Prediction.cs','Core.cs','Feeds.cs','Detect.cs')
    $opts = @('/nologo','/optimize+','/codepage:65001','/resource:heroes.tsv,heroes.tsv','/resource:model.tsv,model.tsv','/r:System.Web.Extensions.dll','/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll")
    $files += @('Reader.cs','Setup.cs','App.cs','SteamTrust.cs','Layout.cs','Dialogs.cs','Chrome.cs')
    $opts += @('/resource:form.tsv,form.tsv')
    $opts += @('/target:winexe','/out:..\LaneScout.exe','/win32icon:Scout.ico','/resource:reader.bin,reader.bin','/resource:Scout.js,Scout.js','/r:System.Windows.Forms.dll')
    & "$fx\csc.exe" $opts $files
    if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
} finally { Pop-Location }
