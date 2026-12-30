param([string]$Game, [string]$Target, [string]$Cache)
$ErrorActionPreference='Stop'
if (!$Game) {
    $Game = Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\TowerFall'
    if (!(Test-Path "$Game\TowerFall.exe")) {
        $Game=(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 251470' -ErrorAction SilentlyContinue).InstallLocation
    }
}
if (!$Game -or !(Test-Path -LiteralPath "$Game\TowerFall.exe")) {
    Add-Type -AssemblyName System.Windows.Forms
    $picker=New-Object System.Windows.Forms.OpenFileDialog
    $picker.Title='Select your installed Steam copy of TowerFall.exe'
    $picker.Filter='TowerFall|TowerFall.exe'
    if ($picker.ShowDialog() -ne 'OK') { throw 'Select TowerFall.exe to continue.' }
    $Game=Split-Path -Parent $picker.FileName
}
$Game=(Resolve-Path -LiteralPath $Game).Path
if (!$Target) { $Target=Join-Path $PSScriptRoot 'Playtest' }
if (!$Cache) { $Cache=Join-Path $PSScriptRoot 'Downloads' }
if ((Get-FileHash -LiteralPath "$Game\TowerFall.exe").Hash -ne 'C1CEC3B29B815E1CFC2755E1B471C6BBE37C915E466779E4B5D756C9B873A55D') { throw 'This preview requires the supported Windows Steam game build 27632138.' }
if (!(Test-Path -LiteralPath "$Game\DarkWorldContent\Levels\DarkWorld")) { throw 'TF.EX online play requires Dark World on both PCs.' }
if (Test-Path -LiteralPath $Target) { throw 'Choose an empty new target directory. An existing installation is never overwritten.' }
[void](New-Item -ItemType Directory -Force -Path $Cache)
function Get-CheckedPackage([string]$Url,[string]$Digest) {
    $file=Join-Path $Cache ([IO.Path]::GetFileName(([uri]$Url).AbsolutePath))
    if (!(Test-Path -LiteralPath $file)) {
        Write-Information -InformationAction Continue -MessageData "Downloading $Url"
        $ProgressPreference='SilentlyContinue'
        Invoke-WebRequest -Uri $Url -OutFile $file -UseBasicParsing
    }
    if ((Get-FileHash -LiteralPath $file).Hash -ne $Digest) { throw "Package digest mismatch. Stop and verify $file" }
    return $file
}
$fort=Get-CheckedPackage 'https://github.com/FortRise/FortRise/releases/download/5.5.2/FortRise.v5.5.2-win-x64.zip' 'AC6CB3F8BE17BBCBB5CBBC171F6444727E9B57A8ED95E163B888D1040A63A5A7'
$ex=Get-CheckedPackage 'https://github.com/Fcornaire/TF.EX/releases/download/v0.38.0/DShad.TF.EX-v0.38.0.zip' '27E680DE42BFA5B9CB944E692E65E924ACBA57389BD7DB5063B2DD6F279244DD'
# TF.EX 0.38.0 includes MessagePack 2.5.302. Use the patched 2.5 line in this new copy only.
$pack=Get-CheckedPackage 'https://api.nuget.org/v3-flatcontainer/messagepack/2.5.303/messagepack.2.5.303.nupkg' '19ACA311C55A6A2A41F5A14EC7E1834FD207BA2D1B22CF7F7611D386453E09CD'
$annotations=Get-CheckedPackage 'https://api.nuget.org/v3-flatcontainer/messagepack.annotations/2.5.303/messagepack.annotations.2.5.303.nupkg' 'CA376151A17A467FC38C5002757B794B12EB9942A750AE0372750D64B42A621D'
$Target=(New-Item -ItemType Directory -Path $Target).FullName
$privateGame=(New-Item -ItemType Directory -Path "$Target\Game").FullName
foreach ($name in 'TowerFall.exe','Content','DarkWorldContent','Gamepad_Config','Steamworks.NET.dll','CSteamworks.dll','steam_api.dll','ReplayExport_Config.xml','SharpDX.dll','SharpDX.DirectInput.dll','Microsoft.Xna.Framework.Xact.dll') {
    Copy-Item -LiteralPath (Join-Path $Game $name) -Destination $privateGame -Recurse
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($fort,$Target)
$rise=Join-Path $Target 'FortRise'
if (!(Test-Path "$rise\FortRise.exe")) {throw 'Unexpected FortRise release layout.'}
[IO.Compression.ZipFile]::ExtractToDirectory($ex,"$rise\Mods")
function Install-CheckedLibrary([string]$Package,[string]$Entry,[string]$OriginalHash) {
    $archive=[IO.Compression.ZipFile]::OpenRead($Package)
    try {
        $library=$archive.GetEntry($Entry)
        if (!$library) { throw "Missing library $Entry in $Package" }
        foreach ($mod in 'DShad.TF.EX','DShad.TF.Replay','DShad.TF.State') {
            $dest=Join-Path "$rise\Mods\$mod" $library.Name
            if ((Get-FileHash -LiteralPath $dest).Hash -ne $OriginalHash) { throw "Unexpected library in $mod" }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($library,$dest,$true)
        }
    } finally { $archive.Dispose() }
}
Install-CheckedLibrary $pack 'lib/net6.0/MessagePack.dll' '31B252AC35FDDF90BA0C161A516C2B0492B915609A40E09FBFED51A9A9B94086'
Install-CheckedLibrary $annotations 'lib/netstandard2.0/MessagePack.Annotations.dll' '54075B44E94AE4D0966585D03D769C9820F0A95AFB09513384599804EAFDF1CE'
$launch=@{GamePath="$privateGame\TowerFall.exe"} | ConvertTo-Json -Compress
[IO.File]::WriteAllText("$rise\launch_override.json",$launch)
if (Test-Path -LiteralPath "$PSScriptRoot\QuiverCoop\QuiverCoop.dll") {
    Copy-Item -LiteralPath "$PSScriptRoot\QuiverCoop" -Destination "$rise\Mods\QuiverCoop" -Recurse
}
[IO.File]::WriteAllText("$Target\ready.txt",$privateGame)
Write-Information -InformationAction Continue -MessageData "Isolated preview ready at $rise"
