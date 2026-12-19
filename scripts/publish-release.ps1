param(
    # Release version, e.g. 1.0.0 (a leading "v" is accepted, so a git tag can be passed as is).
    [Parameter(Mandatory=$true)][string]$Version,
    # Skip the regression, unit and system tests (only for a quick local try; CI always runs them).
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

$Version = $Version.TrimStart('v', 'V')
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3 (got '$Version')." }

if (-not $SkipTests) {
    foreach ($script in @('test-regressions.ps1', 'test-unit.ps1', 'test-system.ps1')) {
        Write-Output "== $script"
        & (Join-Path $PSScriptRoot $script)
        if ($LASTEXITCODE -ne 0) { throw "$script failed; nothing packaged." }
    }
}

# Self-contained single-file build: the shop's machine needs no .NET install.
# Product photos stay as loose files in Images\ next to the exe (ProductImages reads them from there).
# The shop's data lives in %LOCALAPPDATA%\TheCafePOS, so unzipping a new version over an old one keeps it.
$name = "TheCafePOS-v$Version"
$releaseDir = Join-Path $root 'artifacts/release'
$output = Join-Path $releaseDir $name
$zip = Join-Path $releaseDir "$name-win-x64.zip"
if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Recurse -Force }
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }

dotnet publish (Join-Path $root 'TheCafePOS_WPF/TheCafePOS_WPF/TheCafePOS_WPF.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none -p:Version=$Version `
    -o $output
if ($LASTEXITCODE -ne 0) { throw 'Publish failed; nothing packaged.' }

$exe = Join-Path $output 'TheCafePOS_WPF.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'TheCafePOS_WPF.exe is missing from the publish output.' }
$images = @(Get-ChildItem -LiteralPath (Join-Path $output 'Images') -Filter '*.png' -ErrorAction SilentlyContinue)
if ($images.Count -eq 0) { throw 'Images\ is missing from the publish output; product photos would not show.' }

Compress-Archive -Path (Join-Path $output '*') -DestinationPath $zip
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
Write-Output "Packaged $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB, $($images.Count) product photos)"
Write-Output "SHA256 $hash"
Write-Output 'The exe is not code-signed: Windows SmartScreen will warn on first run (More info > Run anyway).'
