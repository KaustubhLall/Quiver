# Quiver 0.1 preview verification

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
