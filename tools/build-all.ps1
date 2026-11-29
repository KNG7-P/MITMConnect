<#
.SYNOPSIS
    Builds Portable archives and Inno Setup installers for MITMConnect (x64 and x86, with-dotnet and without-dotnet).
#>
param(
    [ValidateSet('all', 'x64', 'x86')]
    [string]$Arch = 'all',

    [switch]$FrameworkDependent,
    [switch]$AllVariants,
    [switch]$SkipInstaller,
    [switch]$SkipPortable,
    [string]$OutDir = 'dist'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'MITMConnect\MITMConnect.csproj'
$issFile = Join-Path $root 'mitm.iss'
$distDir = Join-Path $root $OutDir

$version = (dotnet msbuild $project -getProperty:Version -nologo | Select-Object -Last 1).Trim()
if (-not $version) {
    throw "Could not determine Version from $project"
}

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "  MITMConnect Build Pipeline - Version: v$version" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

$iscc = $null
if (-not $SkipInstaller) {
    $possiblePaths = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 5\ISCC.exe"
    )
    foreach ($p in $possiblePaths) {
        if (Test-Path $p) { $iscc = $p; break }
    }
    if (-not $iscc) {
        $cmd = Get-Command iscc -ErrorAction SilentlyContinue
        if ($cmd) { $iscc = $cmd.Source }
    }
    if (-not $iscc) {
        Write-Warning "Inno Setup compiler (ISCC.exe) not found. Installer generation will be skipped."
        $SkipInstaller = $true
    }
}

New-Item -ItemType Directory -Path $distDir -Force | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

$architectures = if ($Arch -eq 'all') { @('x64', 'x86') } else { @($Arch) }
$variants = if ($AllVariants) {
    @($false, $true)
} elseif ($FrameworkDependent) {
    @($true)
} else {
    @($false)
}

foreach ($targetArch in $architectures) {
    $rid = "win-$targetArch"
    foreach ($isFd in $variants) {
        $variantTag = if ($isFd) { 'without_dotnet' } else { 'with_dotnet' }
        $selfContained = if ($isFd) { 'false' } else { 'true' }
        $baseName = "MITMConnect_v${version}_Portable_${targetArch}_${variantTag}"
        $stagingDir = Join-Path $distDir $baseName
        $zipPath = Join-Path $distDir "$baseName.zip"

        if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
        if (Test-Path $zipPath) { Remove-Item $zipPath -Force }

        Write-Host "Publishing $baseName ($rid)..." -ForegroundColor Green
        dotnet publish $project -c Release -r $rid --self-contained $selfContained -o $stagingDir
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $baseName" }

        if (-not $SkipPortable) {
            Write-Host "Creating $zipPath..." -ForegroundColor Gray
            [System.IO.Compression.ZipFile]::CreateFromDirectory($stagingDir, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
        }

        if (-not $SkipInstaller -and -not $isFd) {
            $setupName = "MITMConnect_v${version}_Setup_${targetArch}"
            Write-Host "Building installer $setupName.exe..." -ForegroundColor Green
            & $iscc "/DMyAppVersion=$version" "/DTargetArch=$targetArch" "/DSourcePath=$stagingDir" "/DOutputDir=$distDir" "/DOutputBaseFilename=$setupName" $issFile
            if ($LASTEXITCODE -ne 0) { throw "ISCC failed for $setupName" }
        }
    }
}

Write-Host "Done! Output in: $distDir" -ForegroundColor Cyan
