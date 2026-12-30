#Requires -Version 7.3
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# Use Microsoft's release archive in a fresh directory. No global module install or gallery trust change.
$temp = [IO.Directory]::CreateTempSubdirectory('quiver-pssa-').FullName
$package = Join-Path $temp 'PSScriptAnalyzer.1.25.0.nupkg'
$module = Join-Path $temp 'PSScriptAnalyzer'
Invoke-WebRequest -Uri 'https://github.com/PowerShell/PSScriptAnalyzer/releases/download/1.25.0/PSScriptAnalyzer.1.25.0.nupkg' -OutFile $package -TimeoutSec 60 -MaximumRetryCount 2
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $package).Hash -ne '14e634c828eb98efb9f40b2918ba90f139ed5eccdf663a2a747736d996995d60') {
    throw 'Unexpected PSScriptAnalyzer package digest.'
}
[IO.Compression.ZipFile]::ExtractToDirectory($package, $module)
Import-Module (Join-Path $module 'PSScriptAnalyzer.psd1') -RequiredVersion '1.25.0'

# A disabled or broken analyzer must not silently pass.
$probe = Invoke-ScriptAnalyzer -ScriptDefinition 'Write-Host "probe"' -IncludeRule PSAvoidUsingWriteHost
if ($probe.RuleName -ne 'PSAvoidUsingWriteHost') { throw 'PSScriptAnalyzer self-test failed.' }

$files = @(git -C $root -c core.quotePath=false ls-files --cached --others --exclude-standard -- ':(icase)*.ps1' ':(icase)*.psm1' ':(icase)*.psd1')
if ($LASTEXITCODE -ne 0 -or !$files.Count) { throw 'Could not enumerate PowerShell sources.' }
$issues = @(
    foreach ($file in $files) {
        # Preserve ParseError diagnostics as well as Error and Warning.
        Invoke-ScriptAnalyzer -Path (Join-Path $root $file) | Where-Object Severity -ne 'Information'
    }
)
if ($issues.Count) {
    $issues | Format-List ScriptPath,Line,Column,Severity,RuleName,Message | Out-String | Write-Output
    throw "PSScriptAnalyzer found $($issues.Count) issue(s) in $($files.Count) files."
}
Write-Output "PSScriptAnalyzer 1.25.0 checked $($files.Count) PowerShell files. No warnings, errors or parse failures."
