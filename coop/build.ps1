param([string]$Sdk = "$env:USERPROFILE\.dotnet\dotnet.exe")
$ErrorActionPreference='Stop'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_HOME=(Resolve-Path "$PSScriptRoot/../tools").Path
if (!(Test-Path $Sdk)) { $Sdk='dotnet' }
Push-Location $PSScriptRoot
try {
    & $Sdk build QuiverCoop.csproj -c Release --nologo -v:q -p:UseSharedCompilation=false
    if ($LASTEXITCODE) {throw 'Build failed'}
    & $Sdk build module/QuiverCoop.csproj -c Release --nologo -v:q -p:UseSharedCompilation=false
    if ($LASTEXITCODE) {throw 'Module build failed'}
    foreach($target in 'playtest/QuiverCoop','../local/coop-host/FortRise/Mods/QuiverCoop','../local/coop-guest/FortRise/Mods/QuiverCoop'){
        if($target.StartsWith('..') -and !(Test-Path (Split-Path -Parent $target))){continue}
        [void](New-Item -Path $target -ItemType Directory -Force)
        Copy-Item -LiteralPath 'module/bin/Release/net10.0/QuiverCoop.dll','meta.json' -Destination $target -Force
    }
} finally { Pop-Location }
