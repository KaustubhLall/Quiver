param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\TowerFall', [switch]$Probe,
      [switch]$Simulation)
if ($Probe -and $Simulation) { throw 'Choose either the game probe or the offline network simulation.' }
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$out = if ($Simulation) { 'test-sim' } elseif ($Probe) { 'test-bin' } else { 'Quiver-v0.1.1' }
New-Item -ItemType Directory -Path $out -Force | Out-Null
$package = 'tools\cecil.zip'
if (!(Test-Path -LiteralPath $package)) {
    New-Item -ItemType Directory -Path tools -Force | Out-Null
    Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/mono.cecil/0.11.6/mono.cecil.0.11.6.nupkg' -OutFile $package
}
if ((Get-FileHash $package).Hash -ne 'D2A23832AAA948BA9A01ACC42B5726E34C5F995958F1B30D45C0E7C70B3A72D5') { throw 'Unexpected Cecil package digest' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path $package).Path)
try {
    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('lib/net40/Mono.Cecil.dll'), (Join-Path $PSScriptRoot "$out\Mono.Cecil.dll"), $true)
} finally { $archive.Dispose() }
Copy-Item -LiteralPath 'Cecil-LICENSE.txt' -Destination $out
$refs = @('/r:System.Core.dll',"/r:$out\Mono.Cecil.dll","/r:$GameDir\Steamworks.NET.dll")
foreach ($name in 'Microsoft.Xna.Framework','Microsoft.Xna.Framework.Game','Microsoft.Xna.Framework.Graphics') {
    $file = Get-ChildItem -LiteralPath "$env:windir\Microsoft.NET\assembly\GAC_32\$name" -Filter "$name.dll" -Recurse | Select-Object -First 1
    if (!$file) { throw 'Install XNA Framework 4 via Steam' }
    $refs += "/r:$($file.FullName)"
}
$files = @(Get-ChildItem -Path 'src\*.cs' | ForEach-Object FullName)
if ($Probe) { $files += 'tests\Probe.cs'; $refs += @('/define:PROBE','/r:System.Windows.Forms.dll','/r:System.Drawing.dll') }
if ($Simulation) { $files += @('tests\NetworkTest.cs','tests\LocalDataTest.cs'); $refs += '/define:SIMULATION' }
& $csc /nologo /target:exe /platform:x86 /optimize+ /warn:4 "/out:$out\Quiver.exe" @refs @files
if ($LASTEXITCODE) { throw 'Compile failed' }
& ".\$out\Quiver.exe" --check
if ($LASTEXITCODE) { throw 'Self-check failed' }
