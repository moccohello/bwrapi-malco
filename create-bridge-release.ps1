[CmdletBinding()]
param(
    # The next launcher (NativeAOT Malco.Launcher.exe of the new release line). It is uploaded next to the
    # payload and the payload names it (launcher\next-launcher.json).
    [Parameter(Mandatory)]
    [string]$NewLauncher,

    # Malco.ReleaseTool.exe of this release line (server repository history), which writes the old latest.json format.
    [Parameter(Mandatory)]
    [string]$ReleaseTool,

    [Parameter(Mandatory)]
    [string]$PrivateKey,

    # The latest.json that is public now; the bridge sequence must be above it.
    [Parameter(Mandatory)]
    [string]$PreviousLatest,

    # New directory; upload\ inside it mirrors the publication keys.
    [Parameter(Mandatory)]
    [string]$Output,

    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+$')]
    [string]$Version = "1.0.12",

    [long]$Sequence = 13,

    [string]$ReleaseBaseUrl,

    [string]$Notes = (Join-Path $PSScriptRoot "packaging\bridge-release-notes.json"),

    # Key and fields of the installed launcher policy. The release is verified against it with the smaller
    # limits that launchers installed by Setup 1.0.9 and earlier carry.
    [string]$LauncherPolicy = (Join-Path $PSScriptRoot "packaging\launcher-policy.json"),

    [string]$BwrApiPackage = (Join-Path $env:LOCALAPPDATA "BWRAPI\packages\BwrApi.Client.5.0.0-embedded-preview.78.nupkg"),

    [string]$PackagesPath,

    # Local tests only: replaces telemetry-policy.json in the payload.
    [string]$TelemetryPolicy
)

$ErrorActionPreference = "Stop"

function Invoke-Checked([string]$Step, [string]$Exe, [string[]]$Arguments) {
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Step failed." }
}

$outputRoot = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $outputRoot) { throw "The output already exists: $outputRoot" }
if (-not $ReleaseBaseUrl) { $ReleaseBaseUrl = "https://update.horangmalco.com/releases/$Version/" }
$build = Join-Path $outputRoot "build"
$upload = Join-Path $outputRoot "upload"
$releaseUpload = Join-Path $upload "releases\$Version"
New-Item -ItemType Directory -Path $build, $releaseUpload -Force | Out-Null

$publish = Join-Path $build "publish"
$publishArguments = @("publish", (Join-Path $PSScriptRoot "src\Malco\Malco.csproj"), "-c", "Release", "-r", "win-x64",
    "--self-contained", "false", "-p:Version=$Version", "-p:DebugType=none", "-o", $publish, "-nologo")
if ($PackagesPath) { $publishArguments += "-p:RestorePackagesPath=$PackagesPath" }
Invoke-Checked "Publish" "dotnet" $publishArguments
if ($TelemetryPolicy) { Copy-Item -LiteralPath $TelemetryPolicy -Destination (Join-Path $publish "telemetry-policy.json") -Force }

$payload = Join-Path $build "payload.zip"
& (Join-Path $PSScriptRoot "create-release-payload.ps1") `
    -PublishDirectory $publish `
    -BwrApiPackageDirectory $BwrApiPackage `
    -LauncherExecutable $NewLauncher `
    -LauncherUrl ($ReleaseBaseUrl + "Malco.Launcher.exe") `
    -Version $Version `
    -OutputArchive $payload | Out-Null

$release = Join-Path $build "release"
Invoke-Checked "Release" $ReleaseTool @("create", "--payload", $payload, "--output", $release, "--version", $Version,
    "--update-policy", "required", "--release-sequence", $Sequence, "--release-base-url", $ReleaseBaseUrl,
    "--private-key", $PrivateKey, "--previous-latest", $PreviousLatest)
Copy-Item -LiteralPath (Join-Path $release "latest.json") -Destination (Join-Path $upload "latest.json")
Copy-Item -LiteralPath (Join-Path $release "payload.zip") -Destination (Join-Path $releaseUpload "payload.zip")
Copy-Item -LiteralPath $Notes -Destination (Join-Path $releaseUpload "notes.json")
Copy-Item -LiteralPath $NewLauncher -Destination (Join-Path $releaseUpload "Malco.Launcher.exe")
$verifyPolicy = Get-Content -LiteralPath $LauncherPolicy -Raw | ConvertFrom-Json
$verifyPolicy.maximum_archive_bytes = 12000000
$verifyPolicy.maximum_payload_bytes = 13000000
$verifyPolicyPath = Join-Path $build "verify-launcher-policy.json"
[IO.File]::WriteAllText($verifyPolicyPath, ($verifyPolicy | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
Invoke-Checked "Verify" $ReleaseTool @("verify", "--latest", (Join-Path $upload "latest.json"),
    "--payload", (Join-Path $releaseUpload "payload.zip"), "--launcher-policy", $verifyPolicyPath)
Write-Host "Bridge release $Version (sequence $Sequence): $upload" -ForegroundColor Green
