[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Feed,

    [Parameter(Mandatory)]
    [string]$PayloadArchive,

    [Parameter(Mandatory)]
    [string]$Launcher,

    [Parameter(Mandatory)]
    [string]$InnoCompilerPath,

    [Parameter(Mandatory)]
    [string]$ReleaseToolPath,

    [string]$PublicKey,

    [string]$OutputDirectory = (Join-Path $PSScriptRoot "artifacts\installer")
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

function Resolve-RequiredFile {
    param([string]$Path, [string]$Label)

    $resolved = [IO.Path]::GetFullPath($Path)
    if (-not (Test-Path -LiteralPath $resolved -PathType Leaf)) {
        throw "$Label was not found: $resolved"
    }
    return $resolved
}

$feedPath = Resolve-RequiredFile $Feed "Signed feed"
$archivePath = Resolve-RequiredFile $PayloadArchive "Payload archive"
$launcherPath = Resolve-RequiredFile $Launcher "Launcher"
$isccPath = Resolve-RequiredFile $InnoCompilerPath "Inno Setup compiler"
$releaseTool = Resolve-RequiredFile $ReleaseToolPath "ReleaseTool"

$verifyArguments = @("verify", "--json", "--feed", $feedPath, "--payload", $archivePath)
if ($PublicKey) { $verifyArguments += @("--public-key", $PublicKey) }
$verification = & $releaseTool @verifyArguments 2>&1
if ($LASTEXITCODE -ne 0) { throw "ReleaseTool rejected the feed/payload pair: $verification" }
$release = ($verification -join [Environment]::NewLine) | ConvertFrom-Json
$version = [string]$release.version

$workRoot = Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) (".work-" + $version)
$preparedRoot = Join-Path $workRoot "p"
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $workRoot) { Remove-Item -LiteralPath $workRoot -Recurse -Force }
$versionRoot = Join-Path $preparedRoot "versions\$version"
New-Item -ItemType Directory -Path $versionRoot -Force | Out-Null
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($archivePath, $versionRoot)
    $marker = [ordered]@{ version = $version; sequence = [long]$release.sequence }
    [IO.File]::WriteAllText(
        (Join-Path $versionRoot "malco-release.json"),
        ($marker | ConvertTo-Json),
        ([Text.UTF8Encoding]::new($false)))
    Copy-Item -LiteralPath $launcherPath -Destination (Join-Path $preparedRoot "Malco.Launcher.exe")
    foreach ($name in @("Malco.iss", "language-en-US.isl", "language-ko-KR.isl")) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot "packaging\installer\$name") -Destination (Join-Path $workRoot $name)
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "branding\malco.ico") -Destination (Join-Path $workRoot "malco.ico")

    & $isccPath `
        "/DPreparedRoot=$preparedRoot" `
        "/DAppVersion=$version" `
        "/DInstallerOutput=$outputRoot" `
        (Join-Path $workRoot "Malco.iss")
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup did not create the installer." }
    Write-Host ("Installer created: " + (Join-Path $outputRoot "Malco-$version-Setup.exe")) -ForegroundColor Green
}
finally {
    Remove-Item -LiteralPath $workRoot -Recurse -Force -ErrorAction SilentlyContinue
}
