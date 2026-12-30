param([ValidateSet('quest','versus','dark','controls')] [string]$Mode = 'quest',[int]$Frames=1250)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
if (Get-Process -Name TowerFall,Quiver -ErrorAction SilentlyContinue) { throw 'Game or launcher already running. Skipping live pair.' }
$pipe='QuiverTest'+[Guid]::NewGuid().ToString('N')
$dir=(Resolve-Path 'test-bin').Path
New-Item -ItemType Directory -Force -Path 'evidence' | Out-Null
$exe=Join-Path $dir 'Quiver.exe'
$children=@()
try {
    foreach ($side in 'host','guest') {
        $children+=Start-Process -FilePath $exe -WorkingDirectory $dir -WindowStyle Hidden -ArgumentList @($side,$pipe,$Mode,$Frames) -PassThru
    }
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while (($children | Where-Object { !$_.HasExited }) -and $timer.Elapsed.TotalSeconds -lt (50+$Frames/40)) {
        Start-Sleep -Milliseconds 500
    }
} finally {
    foreach ($child in $children) {
        if (!$child.HasExited -and $child.Path -eq $exe) { $child.Kill(); $child.WaitForExit() }
        Write-Output "Test PID $($child.Id) exit $($child.ExitCode)"
    }
}
foreach ($side in 'host','guest') {
    $log=Join-Path $dir "probe-$side.log"
    Get-Content -LiteralPath $log -Tail 28
    Copy-Item -LiteralPath $log -Destination "evidence\$Mode-$side-$pipe.log"
}
if ($children | Where-Object ExitCode -ne 0) { throw 'Pair did not complete cleanly.' }
