param(
    [string]$InvokyrDir = "",
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"

# Locate dotnet SDK: prefer portable SDK under D:\SoftWare if present, otherwise use dotnet on PATH.
$portableDotnet = "D:\SoftWare\Tools\dotnet-sdk\dotnet.exe"
if (Test-Path $portableDotnet) {
    $dotnet = $portableDotnet
    if (-not $env:NUGET_PACKAGES) {
        $env:NUGET_PACKAGES = "D:\SoftWare\Packages\DotNet\nuget-packages"
    }
    if (-not $env:DOTNET_CLI_HOME) {
        $env:DOTNET_CLI_HOME = "D:\SoftWare\Packages\DotNet\cli-home"
    }
} else {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $cmd) {
        throw ".NET SDK not found. Install .NET 8 SDK or set PATH."
    }
    $dotnet = $cmd.Source
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"

# Auto-detect Invokyr Steam directory if not provided.
if ([string]::IsNullOrWhiteSpace($InvokyrDir)) {
    $candidates = @()
    $steamReg = Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue
    if ($steamReg -and $steamReg.SteamPath) {
        $vdf = Join-Path $steamReg.SteamPath 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            $libs = Select-String -Path $vdf -Pattern '"path"\s+"([^"]+)"' |
                ForEach-Object { $_.Matches[0].Groups[1].Value -replace '\\\\', '\' }
            foreach ($lib in $libs) {
                $candidates += Join-Path $lib 'steamapps\common\Invokyr'
            }
        }
        $candidates += Join-Path $steamReg.SteamPath 'steamapps\common\Invokyr'
    }
    $candidates += @(
        "D:\SteamLibrary\steamapps\common\Invokyr",
        "C:\Program Files (x86)\Steam\steamapps\common\Invokyr"
    )
    $InvokyrDir = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $InvokyrDir) {
        throw "Could not find Invokyr installation. Pass -InvokyrDir <path> explicitly."
    }
}

$interopDll = Join-Path $InvokyrDir "BepInEx\interop\vhs.dll"
if (-not (Test-Path $interopDll)) {
    throw "Missing $interopDll. Launch Invokyr once (until the main menu) with BepInEx 6 IL2CPP so BepInEx\interop is generated."
}

& $dotnet build "$PSScriptRoot\InvokyrHostArmory.csproj" -c Release "-p:InvokyrDir=$InvokyrDir"
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}

$builtDll = Join-Path $PSScriptRoot "bin\Release\InvokyrHostArmory.dll"
Write-Host "Built: $builtDll"

if ($Deploy) {
    $pluginDir = Join-Path $InvokyrDir "BepInEx\plugins\InvokyrHostArmory"
    New-Item -ItemType Directory -Force $pluginDir | Out-Null
    Copy-Item $builtDll (Join-Path $pluginDir "InvokyrHostArmory.dll") -Force
    Write-Host "Deployed to: $(Join-Path $pluginDir 'InvokyrHostArmory.dll')"
}
