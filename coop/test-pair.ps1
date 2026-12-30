param([ValidateRange(0,90)][int]$HalfRtt=0,[int]$Ticks=3200,[int]$Timeout=95,[switch]$Single)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$env:SDL_AUDIODRIVER='dummy'
$env:SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS='0'
$env:QUIVER_PROBE_TICKS="$Ticks"
$run=Get-Date -Format 'yyyyMMdd-HHmmss'
$logs=(New-Item -Path "evidence/coop-$run" -ItemType Directory).FullName
$started=@{}
$relay=$null
$env:QUIVER_PROBE_DELAY="$HalfRtt"
$sides=if($Single){@('host')}else{@('host','guest')}
try {
    if(Get-Process -Name 'TowerFall','Quiver','FortRise' -ErrorAction SilentlyContinue){throw 'An existing game is running. Test skipped.'}
    if(!(Get-Process -Name steam -ErrorAction SilentlyContinue)){ throw 'Start Steam before running the test.' }
    if($HalfRtt) {
        Add-Type -Path (Resolve-Path 'coop/tests/LoopbackDelay.cs').Path
        $relay=[LoopbackDelay]::new($HalfRtt)
    }
    foreach($side in $sides){
        $d=(Resolve-Path "local/coop-$side/FortRise").Path
        if(!$Single -and !(Test-Path "$d/Mods/QuiverCoop/QuiverCoop.dll")){throw 'Build QuiverCoop before testing.'}
        $env:QUIVER_PROBE=$side
        $path=(Resolve-Path "local/coop-$side/Game/TowerFall.exe").Path
        if((Get-Content "$d/launch_override.json" -Raw | ConvertFrom-Json).GamePath -ne $path){throw 'Not an isolated game copy.'}
        $p=Start-Process -FilePath "$d/FortRise.exe" -WorkingDirectory $d -ArgumentList '--nointro' -WindowStyle Hidden -PassThru -RedirectStandardOutput "$logs/$side.txt" -RedirectStandardError "$logs/$side.err"
        $started[$side]=$p
        Write-Information -InformationAction Continue -MessageData "Created isolated $side PID $($p.Id), log $logs"
    }
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while($timer.Elapsed.TotalSeconds -lt $Timeout){
        if(!($started.Values | Where-Object {!$_.HasExited})){break}
        foreach($side in $sides) {
            if((Get-Content "$logs/$side.txt" -Tail 20) -match '(Unhandled exception|\[Critical\]|FATAL|Crash!|Press any key to exit)') { throw "$side startup error" }
        }
        Start-Sleep -Milliseconds 700
    }
} finally {
    if($relay){
        $relay.Dispose()
        "packets=$($relay.Sent) targetOneWayMs=$HalfRtt meanOneWayMs=$([Math]::Round($relay.TotalDelay/[Math]::Max(1L,$relay.Sent),2)) error=$($relay.Error)" | Tee-Object -FilePath "$logs/link.txt"
    }
    foreach($side in $started.Keys){
        $p=$started[$side]
        $d=(Resolve-Path "local/coop-$side/FortRise").Path
        if(!$p.HasExited -and $p.Path -eq "$d\FortRise.exe"){[void]$p.CloseMainWindow(); if(!$p.WaitForExit(1200)){$p.Kill();$p.WaitForExit()}}
        $file="$d/QuiverCoop.log"
        if((Test-Path $file) -and (Get-Item $file).LastWriteTime -ge (Get-Item "$logs").CreationTime){
            Copy-Item -LiteralPath $file -Destination "$logs/$side.log"
            Get-Content $file -Tail 5
        }
        Get-Content "$logs/$side.txt" -Tail 5
        Get-Content "$logs/$side.err" -Tail 3 | Where-Object {$_ -notmatch 'SteamID|serialization path|breakpad'}
    }
}
if($relay -and ($relay.Error -or $relay.Sent -lt 100)){throw 'The delayed link did not carry the test traffic.'}
if($Single){return}
foreach($side in $sides){
    if(!(Select-String -Path "$logs/$side.log" -Quiet -Pattern "END tick=$Ticks players=[1-9][0-9]* ghosts=[1-9][0-9]* control=[1-9]")) {throw "$side did not run two archers and a Quest wave"}
}
$a=@(Get-Content "$logs/host.log"|Where-Object {$_ -match ' CHECK '} |ForEach-Object {$_ -replace '^.* CHECK ',''})
$b=@(Get-Content "$logs/guest.log"|Where-Object {$_ -match ' CHECK '} |ForEach-Object {$_ -replace '^.* CHECK ',''})
if(($a -join "|") -ne ($b -join "|")) {Compare-Object $a $b|Select-Object -First 4;throw 'Divergent simulation samples'}
Write-Information -InformationAction Continue -MessageData "PASS $($a.Count) matching Quest position samples."
