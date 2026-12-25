# Baut die Windows-Variante.
#
#   .\build.ps1 [-KeePassDir "C:\Pfad\zu\KeePass"] [-Test]
#
# Die DLL läuft nur ab der KeePass-Version, gegen die sie gebaut wurde. Für
# Veröffentlichungen deshalb gegen die älteste unterstützte Version bauen (siehe README).
param(
    [string]$KeePassDir = "C:\Program Files\KeePass Password Safe 2",
    [switch]$Test
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2.0

$KeePassDir = $KeePassDir.TrimEnd('\', '/')
$project = Join-Path $PSScriptRoot "src/KeePassPdfExport/KeePassPdfExport.csproj"
$testProject = Join-Path $PSScriptRoot "tests/KeePassPdfExport.Tests/KeePassPdfExport.Tests.csproj"
$out = Join-Path $PSScriptRoot "artifacts/windows"
$testOut = Join-Path $PSScriptRoot "artifacts/windows-tests"
$dist = Join-Path $PSScriptRoot "dist/windows/KeePassPdfExport"

if (-not (Test-Path -LiteralPath (Join-Path $KeePassDir "KeePass.exe"))) {
    throw "KeePass.exe nicht gefunden in: $KeePassDir"
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "dotnet wurde nicht gefunden. Bitte das .NET SDK (ab Version 8) installieren."
}

function Invoke-DotNet {
    param([Parameter(Mandatory = $true)][string[]]$Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments[0]) ist fehlgeschlagen (Exit-Code $LASTEXITCODE). Die Meldung steht oberhalb."
    }
}

foreach ($dir in @($out, $testOut, $dist)) {
    if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
}
New-Item -Path $dist -ItemType Directory -Force | Out-Null

Write-Host "Baue gegen $KeePassDir"
Invoke-DotNet -Arguments @("build", $project, "-c", "Release", "-p:KeePassDir=$KeePassDir", "-o", $out)

# Nur ausliefern, was das Plugin zur Laufzeit braucht.
$files = @(
    "KeePassPdfExport.dll",
    "Microsoft.Web.WebView2.Core.dll",
    "Microsoft.Web.WebView2.WinForms.dll",
    "PdfSharp-gdi.dll",
    "PdfSharp.System.dll",
    "PdfSharp.Shared.dll",
    "QRCoder.dll",
    "Microsoft.Extensions.Logging.Abstractions.dll",
    "Microsoft.Extensions.DependencyInjection.Abstractions.dll",
    "Microsoft.Bcl.AsyncInterfaces.dll",
    "System.Buffers.dll",
    "System.Memory.dll",
    "System.Numerics.Vectors.dll",
    "System.Runtime.CompilerServices.Unsafe.dll",
    "System.Threading.Tasks.Extensions.dll"
)
foreach ($name in $files) {
    Copy-Item -LiteralPath (Join-Path $out $name) -Destination $dist
}
Copy-Item -LiteralPath (Join-Path $out "runtimes/win-x64/native/WebView2Loader.dll") -Destination $dist
foreach ($name in @("LICENSE.txt", "NOTICE.txt", "README.md")) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $dist
}

# BigGustave steckt nur in der Linux-Fassung von PDFsharp.
$licenses = New-Item -Path (Join-Path $dist "licenses") -ItemType Directory
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot "licenses") -Filter *.txt |
    Where-Object { $_.Name -ne "BigGustave.txt" } | Copy-Item -Destination $licenses

if ($Test) {
    Invoke-DotNet -Arguments @("build", $testProject, "-c", "Release", "-p:KeePassDir=$KeePassDir", "-o", $testOut)
    $exe = Join-Path $testOut "KeePassPdfExport.Tests.exe"
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "Tests fehlgeschlagen." }
    & $exe --webview (Join-Path $testOut "webview2.pdf")
    if ($LASTEXITCODE -ne 0) { throw "Test mit WebView2 fehlgeschlagen." }
}

Write-Host "Fertig: $dist" -ForegroundColor Green
Write-Host "Diesen Ordner in den Unterordner 'Plugins' von KeePass kopieren und KeePass neu starten."
