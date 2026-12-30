# Quiver 0.1.1 preview verification

Checked with the supported Windows Steam installation on December 29, 2026. The 0.1.1 release binary passed its offline self-check. The separate simulation build used the same timing, input, save and keyboard code.

## 0.1.1 checks

- Ran 50,000 paired updates across delays of two through six frames with missed, repeated and reordered packets. The test also checks malformed histories, mismatched versions, signatures, roles, lobby identity and content.
- Exchanged isolated profiles using real game data types. Swapped host with one file missing, merged different clears, restored unlocks and settings, checked times and counters, rejected damaged data and restored a backup.
- Prepared the patched keyboard menu methods and exercised rebind, conflict swap, cancellation, exit, reset and local file persistence. Two offscreen game clients entered Keyboard Config at update 143, assigned different keys, canceled a second edit and returned to Control Options at update 222. Both exited successfully. This exercises rendering without assessing visual layout.
- Ran two real-time threads with 35 ms synthetic transit each way, periodic omissions and ten consecutive first transmissions suppressed. Over 360 applied inputs per player the median was 50.0 ms on both sides. The 95th percentile was 50.5 ms for the host and 50.4 ms for the guest. The longest sample took 102.9 ms. Timing varies with scheduling.
- Simulated 3,600 applied inputs per player per scenario. On stable 60, 70 and 80 ms round trips, the same transport at five frames measured 83.3 ms and at the selected three frames measured 50.0 ms. This comparison isolates the delay setting. It does not benchmark the previous Steam transport.

| Simulated RTT | Guest p99 with faults | Longest guest sample with faults |
| --- | ---: | ---: |
| 60 ms | 50.0 ms | 229.3 ms |
| 70 ms | 53.3 ms | 234.3 ms |
| 80 ms | 58.3 ms | 239.3 ms |

The fault runs include asymmetric transit, jitter, loss, duplicates, reordering and a 200 ms two-way outage. Both players recovered all expected inputs in order. Long outages still interrupt play. These numbers describe time between sampling a controller and applying it to a game update. They exclude physical controller latency, display latency and real Steam routing.

The release executable verified a signed-in Steam license, created and left an empty private lobby without sending invitations and checked 120 delayed input samples through the new Steam gameplay channel on the same account.

## 0.1.1 paired gameplay

Two licensed processes on the same machine ran over a named pipe with 35 ms added per direction. The guest's receiver also paused for 130 ms every 240 frames. Both sides periodically omitted a packet. All four runs negotiated three frames and exited successfully. The tests reached active play and checked the two player entities. They did not complete a full campaign.

| Mode | In-level updates per process | Updates with two players |
| --- | ---: | ---: |
| Quest | 689 | 680 |
| Dark World | 404 | 377 |
| Versus, Last Man Standing | 689 | 689 |

**Pending on two PCs for 0.1.1** — verify the private invitation and gameplay channel, edit and cancel key bindings on both PCs, complete a Quest stage, change volume, exit, swap hosts and verify the map and options. Compare both timing logs during a level. Repeat for Dark World and Versus. The prior results below apply to 0.1.0.

## Historical 0.1.0 game tests

Checked on December 29, 2026 with Windows Steam build 27632138 and the Dark World DLC. The game is the locally installed XNA version. Two independent game processes used a local named pipe for this gameplay test. No invitation was sent to another Steam account.

## What ran

Each pair started at the title screen with a shared seed. Scripted controller input selected a mode, joined two archers, selected a stage and exercised movement, jumping, dodging and shooting. The test stalled the guest's receive loop for 130 ms every 240 packets after the initial batch. Every process completed 2,251 updates, including menus, and exited successfully.

| Mode | In-level updates per process | Updates with two player entities per process |
| --- | ---: | ---: |
| Quest | 1,479 | 1,110 |
| Dark World | 1,344 | 502 |
| Versus, Last Man Standing | 1,629 | 1,629 |

The mode check reads the running round logic, and the count reads the level's player collection. Counts include transitions within the level. They measure neither victories nor latency. The sampled state checks agreed throughout these runs. That check covers selected fields, not every enemy and projectile.

Two earlier test failures led to read-only shared access for content files and a test harness that waits for the final queued samples before closing its pipe. The installed executable and save hashes were unchanged.

## Independent checks

- The offline self-test exercises 10,000 paired samples, input ordering, quantization, delay, disconnected slots, malformed input, state mismatch, render randomness isolation, lobby identity and handshake validation.
- A logged-in Steam client verified the license, created a private two-seat lobby, checked ownership, capacity, sole membership and metadata, locked it and left.
- Steam P2P loopback returned 120 synthetic controller samples to the same account in order. This tests the native API and packet format. The paired gameplay tests use a different transport.

## What still needs two players

1. On two Windows PCs, start matching builds with separate licensed Steam accounts. Confirm an invitation reaches the selected friend and an unrelated invitation is ignored.
2. Play a full Quest stage. Confirm two independent controllers can move, shoot, die and revive, and both clients reach the same result.
3. Repeat in Dark World with both DLC licenses, then test a Versus rematch. Check that a mixed-DLC pair sees only the base modes.
4. Check late packets, Steam relay routing, disconnect recovery and different display refresh rates. Compare the final frame and scene entries in the local logs after any disagreement.

A local pass does not establish internet playability, end-to-end invitation delivery, cross-machine determinism or support for every level.
