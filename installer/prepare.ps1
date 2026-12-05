$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$payloadRoot = Join-Path $PSScriptRoot "payload"
$publishRoot = Join-Path $PSScriptRoot "_publish"
$rids = @("win-x64", "win-x86", "win-arm64")

New-Item -ItemType Directory -Force -Path $payloadRoot, $publishRoot | Out-Null

foreach ($rid in $rids) {
    foreach ($root in @($payloadRoot, $publishRoot)) {
        $directory = Join-Path $root $rid
        if (Test-Path $directory) {
            Remove-Item -LiteralPath $directory -Recurse -Force
        }
    }
}

$publishScript = Join-Path $repositoryRoot "scripts\publish-all.ps1"
& $publishScript -OutputRoot $publishRoot
if ($LASTEXITCODE -ne 0) {
    throw "Application publishing failed with exit code $LASTEXITCODE."
}

$versions = @()
foreach ($rid in $rids) {
    $publishedDirectory = Join-Path $publishRoot $rid
    $executable = Join-Path $publishedDirectory "AmongUsModManager.exe"
    if (-not (Test-Path $executable)) {
        throw "The published executable is missing: $executable"
    }

    $versions += (Get-Item $executable).VersionInfo.ProductVersion
}

if (($versions | Select-Object -Unique).Count -ne 1) {
    throw "Published architecture builds do not have the same file version: $($versions -join ', ')"
}

foreach ($rid in $rids) {
    Move-Item -LiteralPath (Join-Path $publishRoot $rid) -Destination $payloadRoot
}

$licenseNotice = [System.IO.File]::ReadAllText(
    (Join-Path $PSScriptRoot "LICENSE.notice.txt"),
    [System.Text.Encoding]::UTF8
)
$licenseText = [System.IO.File]::ReadAllText(
    (Join-Path $repositoryRoot "LICENSE"),
    [System.Text.Encoding]::UTF8
)
$combinedLicense = $licenseNotice.TrimEnd() + "`r`n`r`n" + $licenseText.TrimStart()
$licensePath = Join-Path $payloadRoot "LICENSE.txt"
[System.IO.File]::WriteAllText(
    $licensePath,
    $combinedLicense,
    [System.Text.UTF8Encoding]::new($true)
)

$iconSource = Join-Path $repositoryRoot "src\AmongUsModManager\Resources\icon.ico"
Copy-Item -LiteralPath $iconSource -Destination (Join-Path $payloadRoot "icon.ico") -Force
New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot "output") | Out-Null

Write-Host "Installer inputs are ready in: $payloadRoot" -ForegroundColor Green
Write-Host "Compile with: ISCC.exe `"$PSScriptRoot\AmongUsModManager.iss`""
Write-Host "Installer version: $($versions[0])"
