# Free read-only vulnerability lookups. An unavailable database is a failed check.
$ErrorActionPreference = 'Stop'
$found = $false
$headers = @{}
$retry = @{}
if ($PSVersionTable.PSVersion.Major -ge 7) { $retry = @{ MaximumRetryCount=2; RetryIntervalSec=3 } }
if ($env:QUIVER_ADVISORY_TOKEN) { $headers.Authorization = "Bearer $env:QUIVER_ADVISORY_TOKEN" }
foreach ($pkg in @(@('Lib.Harmony.Thin','2.4.0'),@('Microsoft.Extensions.Logging.Abstractions','9.0.6'),@('MonoMod.Utils','25.0.12'),@('MessagePack','2.5.303'),@('MessagePack.Annotations','2.5.303'),@('Mono.Cecil','0.11.6'),@('Steamworks.NET','7.0.0'),@('SharpDX','2.6.0'),@('SharpDX.DirectInput','2.6.0'))) {
    $name, $version = $pkg
    $body = @{package=@{name=$name;ecosystem='NuGet'};version=$version} | ConvertTo-Json -Compress
    $osv = Invoke-RestMethod -Method Post -Uri 'https://api.osv.dev/v1/query' -ContentType 'application/json' -Body $body -TimeoutSec 30 @retry
    if ($null -eq $osv -or $osv.error -or $osv.next_page_token) { throw "Incomplete OSV response for $name" }
    $url = 'https://api.github.com/advisories?ecosystem=nuget&affects=' + [uri]::EscapeDataString("$name@$version") + '&per_page=100'
    $github = Invoke-RestMethod -Uri $url -Headers $headers -TimeoutSec 30 @retry
    if ($null -eq $github -or $github.message -or $github.Count -ge 100) { throw "Incomplete GitHub response for $name" }
    [pscustomobject]@{Package=$name;Version=$version;OSV=$osv.vulns.Count;GitHub=$github.Count}
    if ($osv.vulns.Count -or $github.Count) {
        $found = $true
        $osv.vulns | Select-Object id,summary
        $github | Select-Object ghsa_id,cve_id,summary
    }
}
if ($found) { throw 'Review the matching advisories before shipping.' }
