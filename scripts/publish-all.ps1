<#
.SYNOPSIS
Publishes all supported architectures as a release build.
.DESCRIPTION
Use -PreRelease to mark the build as a pre-release and disable app update checks.
#>
param(
    [switch]$PreRelease,
    [string]$OutputRoot
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $baseRoot = Join-Path $repositoryRoot "artifacts\Release"
}
elseif ([System.IO.Path]::IsPathRooted($OutputRoot)) {
    $baseRoot = $OutputRoot
}
else {
    $baseRoot = Join-Path $repositoryRoot $OutputRoot
}
$projectFile = Join-Path $repositoryRoot "src\AmongUsModManager\AmongUsModManager.csproj"

$rids = @("win-x64", "win-x86", "win-arm64")

foreach ($rid in $rids) {
    $archTarget = switch ($rid) {
        "win-x86" { "x86" }
        "win-arm64" { "ARM64" }
        default { "x64" }
    }

    $outputDirectory = Join-Path $baseRoot $rid
    $publishArguments = @(
        $projectFile,
        "-c", "Release",
        "-r", $rid,
        "--self-contained", "true",
        "-p:PlatformTarget=$archTarget",
        "-p:IsPreReleaseBuild=$($PreRelease.IsPresent.ToString().ToLowerInvariant())",
        "-p:WindowsPackageType=None",
        "-p:PublishSingleFile=false",
        "-o", $outputDirectory
    )

    Write-Host "--- Publishing $rid (multi-file, .NET included) ---" -ForegroundColor Cyan
    & dotnet publish @publishArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Publish failed for $rid; dotnet exited with code $LASTEXITCODE."
    }
}

Write-Host "`n--- All self-contained multi-file publishes completed! ---" -ForegroundColor Green
Write-Host "Output folder: $baseRoot"