@echo off
setlocal
cd /d "%~dp0"
if exist "Playtest\ready.txt" goto play
echo Quiver Quest for TF.EX - untested beta 1 - first run
echo Keep Steam running. This creates an isolated copy of your installed game.
echo Setup verifies FortRise and TF.EX from GitHub and MessagePack from NuGet.
powershell.exe -NoLogo -NoProfile -File "%~dp0Setup.ps1"
if errorlevel 1 goto failed
:play
if not exist "Playtest\FortRise\Mods\QuiverCoop\QuiverCoop.dll" goto failed
if not exist "Playtest\FortRise\FortRise.exe" goto failed
if not exist "Playtest\FortRise\launch_override.json" goto failed
set "QUIVER_PROBE="
set "QUIVER_PROBE_DELAY="
set "QUIVER_PROBE_TICKS="
start "Quiver Quest Preview" /D "%~dp0Playtest\FortRise" "%~dp0Playtest\FortRise\FortRise.exe" --nointro
exit /b 0
:failed
echo Setup could not finish. See README.txt and the message above.
pause
exit /b 1
