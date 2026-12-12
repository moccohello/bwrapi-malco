[CmdletBinding()]
param(
    # Output of `dotnet publish src\Malco\Malco.csproj -r win-x64` (NativeAOT Malco.exe, bwrapi natives, notices).
    [Parameter(Mandatory)]
    [string]$PublishDirectory,

    # The launcher replaces itself from launcher/Malco.Launcher.exe of the current release.
    [Parameter(Mandatory)]
    [string]$LauncherExecutable,

    [Parameter(Mandatory)]
    [string]$OutputArchive
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression

$publishRoot = [IO.Path]::GetFullPath($PublishDirectory).TrimEnd('\')
$launcherPath = [IO.Path]::GetFullPath($LauncherExecutable)
$outputPath = [IO.Path]::GetFullPath($OutputArchive)

# BwrSession looks for bwrapi.dll beside the program (own width) and in runtimes/win-x86/native (x86 games); each injector sits beside its DLL.
$required = @(
    "Malco.exe",
    "bwrapi.dll",
    "bwrapi-inject.exe",
    "runtimes/win-x86/native/bwrapi.dll",
    "runtimes/win-x86/native/bwrapi-inject.exe",
    "assets/overlay-mutalisk.ico",
    "LICENSE.txt",
    "licenses/BwrApi.Client.LICENSE.txt",
    "licenses/BwrApi.Client.THIRD_PARTY_NOTICES.md",
    "licenses/dotnet.LICENSE.txt",
    "licenses/dotnet.THIRD-PARTY-NOTICES.txt"
)
foreach ($path in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishRoot $path.Replace('/', '\')) -PathType Leaf)) {
        throw "The publish output lacks $path"
    }
}

# A launcher built with another feed or key would never accept the published feed and could not be replaced again.
$project = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot "src\Malco.Launcher\Malco.Launcher.csproj") -Raw)
$launcherBytes = [IO.File]::ReadAllBytes($launcherPath)
$launcherText = [Text.Encoding]::UTF8.GetString($launcherBytes) + [Text.Encoding]::Unicode.GetString($launcherBytes)
foreach ($name in @("MalcoFeedUrl", "MalcoFeedPublicKey")) {
    $expected = $project.SelectSingleNode("/Project/PropertyGroup/$name").InnerText
    if (-not $launcherText.Contains($expected)) { throw "$launcherPath does not carry the $name of Malco.Launcher.csproj" }
}

# data/ and logs/ appear when Malco ran from the publish folder; they belong to that run, not to the release.
$entries = [ordered]@{}
foreach ($file in Get-ChildItem -LiteralPath $publishRoot -File -Recurse | Where-Object { $_.Extension -ne ".pdb" }) {
    $name = $file.FullName.Substring($publishRoot.Length + 1).Replace('\', '/')
    if ($name -like "data/*" -or $name -like "logs/*") { continue }
    $entries[$name] = $file.FullName
}
$entries["launcher/Malco.Launcher.exe"] = $launcherPath

New-Item -ItemType Directory -Path (Split-Path -Parent $outputPath) -Force | Out-Null
$stream = [IO.File]::Open($outputPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
$archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $false)
try {
    foreach ($name in $entries.Keys | Sort-Object) {
        $entry = $archive.CreateEntry($name, [IO.Compression.CompressionLevel]::Optimal)
        $input = [IO.File]::OpenRead($entries[$name])
        $output = $entry.Open()
        try { $input.CopyTo($output) } finally { $output.Dispose(); $input.Dispose() }
    }
}
finally {
    $archive.Dispose()
    $stream.Dispose()
}
Write-Output $outputPath
