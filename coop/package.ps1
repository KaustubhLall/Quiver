$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dir=(New-Item -ItemType Directory -Force -Path '../release/quest-beta1').FullName
$zip="$dir\Quiver-Quest-TFEX-v0.1.0-beta.1-win-x64.zip"
if(Test-Path -LiteralPath $zip){throw 'Preview ZIP already exists. Choose a new version for a new build.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
function Add-Entry([string]$file,[string]$name){
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Resolve-Path -LiteralPath $file).Path,$name)
}
try{
    foreach($name in 'Play Quiver Quest.cmd','README.txt','Setup.ps1','QuiverCoop/QuiverCoop.dll','QuiverCoop/meta.json'){
        Add-Entry "playtest/$name" $name
    }
    foreach($name in 'QuiverCoop.csproj','Campaign.cs','ConfirmedInputs.cs','QuestSession.cs','module/QuiverCoop.csproj','module/QuiverModule.cs','meta.json','build.ps1','test-pair.ps1','tests/LoopbackDelay.cs'){
        Add-Entry $name "Source/coop/$name"
    }
} finally {$archive.Dispose()}
$hash=(Get-FileHash -LiteralPath $zip).Hash
"$hash  $(Split-Path -Leaf $zip)" | Set-Content "$dir\SHA256SUMS.txt" -Encoding ascii
Write-Information -InformationAction Continue -MessageData "Packaged $zip"
Write-Information -InformationAction Continue -MessageData $hash
