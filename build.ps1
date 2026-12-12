param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    # Folder of the BwrApi.Client package when it is not on the public feed yet.
    [string]$PackageSource,

    # Where NuGet keeps restored packages; empty takes the user's default.
    [string]$PackagesPath,

    # Where build and publish output go; empty takes artifacts\ beside this script.
    [string]$ArtifactsPath = (Join-Path $PSScriptRoot "artifacts"),

    # Release version written into Malco.exe and Malco.Launcher.exe; empty keeps Directory.Build.props.
    [string]$Version,

    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) { throw ".NET SDK was not found." }

# NativeAOT finds the C++ linker through vswhere.
if (-not (Get-Command vswhere -ErrorAction SilentlyContinue)) {
    $installer = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer"
    if (Test-Path $installer) { $env:PATH += ";$installer" }
}

$solution = Join-Path $PSScriptRoot "Malco.sln"
$common = @("--artifacts-path", $ArtifactsPath)
$restore = @()
if ($PackagesPath) {
    $common += "-p:RestorePackagesPath=$PackagesPath"
}
if ($PackageSource) {
    $restore += @("-p:RestoreSources=$PackageSource", "-p:RestoreAdditionalProjectSources=https://api.nuget.org/v3/index.json")
}

function Invoke-Dotnet {
    param([string]$Step, [string[]]$Arguments)

    & $dotnet.Source @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Step failed." }
}

Invoke-Dotnet "Restore" (@("restore", $solution) + $common + $restore)
Invoke-Dotnet "Build" (@("build", $solution, "--configuration", $Configuration, "--no-restore") + $common)
if (-not $SkipTests) {
    Invoke-Dotnet "Tests" (@("test", $solution, "--configuration", $Configuration, "--no-build") + $common)
}
$publishVersion = @()
if ($Version) { $publishVersion += "-p:Version=$Version" }
foreach ($project in @("src\Malco\Malco.csproj", "src\Malco.Launcher\Malco.Launcher.csproj")) {
    Invoke-Dotnet "Publish $project" (@("publish", (Join-Path $PSScriptRoot $project), "--configuration", $Configuration, "--no-restore", "-p:Platform=x64") + $publishVersion + $common)
}

Write-Host "Done. Publish output: $(Join-Path $ArtifactsPath 'publish')" -ForegroundColor Green
