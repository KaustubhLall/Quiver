# Quiver v1.0.0 · Test report

Tested December 29, 2026 on Windows with Steam build 27632138 and Dark World installed. The first stable build carries forward the 0.1.1 gameplay, networking and profile format. It adds Windows file version information, a versioned launcher banner and release documentation.

Friends have played Quiver together over Steam. That informal play motivated the latency, keyboard and save changes in 0.1.1. The repeatable tests below distinguish the v1 release executable from the simulation and paired gameplay builds.

## Release executable

The Windows launcher verified the installed game and library hashes and passed its offline self-check. With Steam signed in, the same executable created and left a private two-seat lobby without inviting anyone. It sent 120 delayed samples through Steam gameplay channel 24 to the same account and checked the returned values. This checks Steam API integration on one PC.

## Offline and simulated connections

- Ran 50,000 paired updates across delays of two through six frames with missed, repeated and reordered packets. The test also checks malformed histories, mismatched versions, signatures, roles, lobby identity and content.
- Exchanged isolated profiles using real game data types. Swapped host with one file missing, merged different clears, restored unlocks and settings, checked times and counters, rejected damaged data and restored a backup.
- Prepared the patched keyboard menu methods and exercised rebind, conflict swap, cancellation, exit, reset and local file persistence. Two offscreen game clients entered Keyboard Config at update 143, assigned different keys, canceled a second edit and returned to Control Options at update 222. Both exited successfully. This exercises rendering without assessing visual layout.
- Ran two real-time threads with 35 ms synthetic transit each way, periodic omissions and ten consecutive first transmissions suppressed. Over 360 applied inputs per player the median was 50.1 ms on both sides. The 95th percentile was 50.9 ms for the host and 51.0 ms for the guest. The longest sample took 102.8 ms. Timing varies with scheduling.
- Simulated 3,600 applied inputs per player per scenario. On stable 60, 70 and 80 ms round trips, the same transport at five frames measured 83.3 ms and at the selected three frames measured 50.0 ms. This comparison isolates the delay setting. It does not benchmark the previous Steam transport.

| Simulated RTT | Guest p99 with faults | Longest guest sample with faults |
| --- | ---: | ---: |
| 60 ms | 50.0 ms | 229.3 ms |
| 70 ms | 53.3 ms | 234.3 ms |
| 80 ms | 58.3 ms | 239.3 ms |

The fault runs include asymmetric transit, jitter, loss, duplicates, reordering and a 200 ms two-way outage. Both players recovered all expected inputs in order. Long outages still interrupt play. These numbers describe time between sampling a controller and applying it to a game update. They exclude physical controller latency, display latency and real Steam routing.

## Paired gameplay

Two licensed processes on the same machine ran over a named pipe with 35 ms added per direction. The guest's receiver also paused for 130 ms every 240 frames. Both sides periodically omitted a packet. The three gameplay runs lasted 1,451 updates each. The keyboard test lasted 431 updates. All four runs negotiated three frames and exited successfully. The tests reached active play and checked the two player entities. They did not complete a full campaign.

| Mode | In-level updates per process | Updates with two players |
| --- | ---: | ---: |
| Quest | 689 | 680 |
| Dark World | 554 | 377 |
| Versus, Last Man Standing | 839 | 839 |

**Still to verify on two PCs with v1.0.0** — verify the private invitation and gameplay channel, edit and cancel key bindings on both PCs, complete a Quest stage, change volume, exit, swap hosts and verify the map and options. Compare both timing logs during a level. Repeat for Dark World and Versus.

## Reproduce the checks

Use the [build instructions](https://github.com/KaustubhLall/Quiver/blob/v1.0.0/README.md#build-and-verify) on a Windows PC with the supported installation. Run the following from the source directory in PowerShell. Close any active Quiver or TowerFall session first. The paired checks use isolated test profiles and require a signed-in licensed Steam account.

```powershell
.\build.ps1
.\Quiver-v1.0.0\Quiver.exe --lobby-check
.\Quiver-v1.0.0\Quiver.exe --loopback-check
.\build.ps1 -Simulation
.\build.ps1 -Probe
.\tests\run-pair.ps1 -Mode controls -Frames 430
foreach ($mode in 'quest','dark','versus') {
    .\tests\run-pair.ps1 -Mode $mode -Frames 1450
}
```

Earlier reports are available for [0.1.1](https://github.com/KaustubhLall/Quiver/blob/v0.1.1/TESTING.md) and [0.1.0](https://github.com/KaustubhLall/Quiver/blob/v0.1.0/TESTING.md).
