# Quiver · TowerFall online for two

[![CodeQL](https://github.com/KaustubhLall/Quiver/actions/workflows/codeql.yml/badge.svg?branch=main&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/codeql.yml?query=branch%3Amain+event%3Apush) [![Dependency audit](https://github.com/KaustubhLall/Quiver/actions/workflows/dependencies.yml/badge.svg?branch=main&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/dependencies.yml?query=branch%3Amain+event%3Apush) [![Regression and scripts](https://github.com/KaustubhLall/Quiver/actions/workflows/quality.yml/badge.svg?branch=main&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/quality.yml?query=branch%3Amain+event%3Apush) [![Malware and signatures](https://github.com/KaustubhLall/Quiver/actions/workflows/release-audit.yml/badge.svg?branch=main&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/release-audit.yml?query=branch%3Amain+event%3Apush) [![Repository OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/KaustubhLall/Quiver/badge)](https://scorecard.dev/viewer/?uri=github.com/KaustubhLall/Quiver)

Play **Quest, Dark World or Versus** with a Steam friend on separate Windows PCs. Each PC runs its own copy of TowerFall Ascension. Quiver uses a private Steam lobby and sends controller inputs between the games. No video streaming, extra account or dedicated server is required.

**[Download Quiver v1.0.0 for Windows](https://github.com/KaustubhLall/Quiver/releases/tag/v1.0.0)** · [Verify your download](https://github.com/KaustubhLall/Quiver/blob/v1.0.0/VERIFY.md) · [Known issues and fixes](https://github.com/KaustubhLall/Quiver/blob/v1.0.0/KNOWN_ISSUES.md) · [Interactive walkthrough](https://kaustubh-lall.dev/projects/quiver/)

Quiver is an unofficial mod. Each player needs a licensed Windows Steam installation of **TowerFall Ascension 1.3.3.3, Steam build 27632138**. Both players need the expansion to play Dark World. The ZIP contains no game executable, assets, music, Steam binaries or decompiled game files.

## Upgrading

Close both launchers. Extract `Quiver-v1.0.0-win-x86.zip` into a fresh folder on each PC. Version 1.0.0 keeps the gameplay protocol, pair profiles and local keyboard bindings from 0.1.1. Keep the files under `%LOCALAPPDATA%\Quiver` in place. Version 0.1.0 never wrote a save, so those sessions cannot be imported.

## Play with a friend

1. On **both PCs**, launch TowerFall normally once through Steam, then exit the game. Stay signed in to Steam online. Both players must be Steam friends.
2. Download **Quiver-v1.0.0-win-x86.zip** from [Releases](https://github.com/KaustubhLall/Quiver/releases/tag/v1.0.0), extract it into its own writable folder, and run **Quiver.exe**. Keep the other files beside the launcher. No administrator access is needed.
3. **Guest first** — choose **J**, press Enter, and select the host's number from the friend list. Wait at the invite prompt.
4. **Host** — choose **H**, select the guest, then type **INVITE** and press Enter. Only that command sends the invitation.
5. **Guest** — accept the Steam lobby invitation while Quiver is waiting. If Steam doesn't deliver the callback, paste the numeric lobby ID displayed by the host into Quiver and press Enter.
6. Wait for both games to load. Let the host navigate to **Co-op → Quest**, **Co-op → Dark World** or **Versus**. At character select each player presses A on their own controller. The host is player one and the guest is player two.

If the wrong person was selected, press Escape during setup. F12 exits during play. To reconnect, close both sessions and run the launchers again. For the original experience, start TowerFall normally through Steam.

## Controls

Use the first XInput controller on each PC or use the keyboard. Both PCs can use the same keys.

| Action | Keyboard | Controller |
| --- | --- | --- |
| Move or aim | Arrow keys | D-pad or left stick |
| Jump or confirm | Z or Space | A |
| Shoot | X | X |
| Alternate shot or back | C or Escape | B |
| Dodge | V, Left Shift or A | Shoulder buttons or triggers |
| Show arrows | S | Y |
| Start or pause | Enter | Start |

### Change the keyboard layout

Open **Options → Controls → Configure Keyboard**. Each player edits the keyboard on their own PC. Use the arrow keys to select a row and Enter to listen for a new key. Press the desired key once. If another action uses it, the two bindings swap. Escape cancels a pending change. Press Escape again to leave the shared menu for both players. The D-pad, A and B also navigate, select and cancel. Backspace resets the defaults when no change is pending. F12 remains reserved for exit. XInput buttons stay fixed.

Bindings persist in `%LOCALAPPDATA%\Quiver\Quiver.keys`. Quiver sends no key names or raw keyboard events to the other computer.

## Progress and host swaps

Quiver writes a separate paired profile to **both PCs** under `%LOCALAPPDATA%\Quiver`. Each pair of Steam accounts has one profile. You can switch hosts. When you reconnect, Quiver combines earned Quest and Dark World clears, tower reveals and completed unlock flags. It keeps the faster positive times and the larger attempt and death counts. The more recently revised settings win, with the host breaking ties. These include volume, fullscreen, effects, replay options and hold to pause. Keep the .qvp file and its .bak backup together.

Finish the stage and let the results appear before quitting. An unfinished round cannot resume mid-level. Quiver excludes Trials, partial yellow-gem collections, Steam achievements, Versus unlock counters and the original game's save. An in-game reset on one PC cannot erase a clear that still exists on the other. Check Quiver.log for write errors.

## Compatibility and limitations

- Supports Steam Windows build **27632138** (game version 1.3.3.3) with XNA 4 and .NET Framework 4.5 or newer. It checks the game and Steam library hashes and requires a logged-in account with the game license. Dark World is available only when both players have it installed and licensed.
- The mod leaves the installed game files alone and disables the normal save coroutine. Keep it in a separate directory.
- After loading, both games agree on 2–6 frames of delay using the measured connection. A stable 60–80 ms round trip typically selects three frames, about 50 ms at 60 Hz. Rendering and hardware add more latency. Late inputs can still pause play. A disagreement in sampled state ends the session. There is no rollback, mid-game joining or automatic resync.
- Look in each PC's local Quiver.log for the agreed delay and timing entries every 300 updates. Sample-to-apply measures controller sampling through input delivery to the game. Receive time includes polling and waiting. Draw gaps measure time between calls to draw the game. Recovered counts samples supplied by a later packet, including out-of-order arrival. Route and queued packets describe Steam at the time of logging.
- Use the stock levels. Workshop, editor, simultaneous mods and more than two players are unsupported. Local testing cannot establish cross-PC determinism, invite delivery or network quality.
- Use this with a trusted Steam friend. The game ships the legacy [Steam P2P API](https://partner.steamgames.com/doc/api/isteamnetworking), which can establish a direct connection or use a relay. Never post private lobby IDs. Quiver has no telemetry service. Review the local Quiver.log for troubleshooting. Copy it before restarting, then remove personal paths and identifiers before sharing excerpts.

See [Known issues and fixes](https://github.com/KaustubhLall/Quiver/blob/v1.0.0/KNOWN_ISSUES.md) for invite timeouts, lost input, profile recovery and controller setup. [Report a bug](https://github.com/KaustubhLall/Quiver/issues/new/choose) with the steps and version.

## Download checks

[Signature instructions](VERIFY.md) · [CycloneDX inventory](https://github.com/KaustubhLall/Quiver/releases/download/v1.0.0/v1.0.0.cdx.json) · [Security policy](SECURITY.md) · [Report a vulnerability](https://github.com/KaustubhLall/Quiver/security/advisories/new)

The first four badges show the latest push checks on `main`. OpenSSF Scorecard covers the whole repository. The release check downloads `Quiver-v1.0.0-win-x86.zip`, verifies its Sigstore signature and the signature of the launcher, checks its contents, and runs ClamAV on the release and pinned downloads. [Weekly checks](https://github.com/KaustubhLall/Quiver/actions/workflows/weekly.yml) cover both editions. Tests simulate inputs and network conditions. They do not establish that a live game will stay in sync.

[ClamAV standalone scan](https://github.com/KaustubhLall/Quiver/actions/runs/52836308351) and Microsoft Defender (definitions 1.469.44.0) reported no threats in the release and pinned downloads on December 30, 2026. [Look up this ZIP by SHA-256 on VirusTotal](https://www.virustotal.com/gui/file/b513cfda1e574fca8b52dc21180c3938944b8b7117bc4ca7b0cbfb7b0f28dede). A report may be unavailable. This link does not submit the file.

## Build and verify

On Windows with PowerShell and the Steam game installed, run `./build.ps1` from the project folder. For a different game library pass `-GameDir 'D:\SteamLibrary\steamapps\common\TowerFall'`. The script fetches a fixed [Mono.Cecil](https://github.com/jbevain/cecil) package from NuGet, verifies its SHA-256 and compiles an x86 launcher using the .NET Framework compiler. Its MIT license is included.

| Command from the build folder | Effect |
| --- | --- |
| `Quiver.exe --check` | Verify the supported game, in-memory hooks, paired input queues and malformed packet handling offline |
| `Quiver.exe --steam-check` | Verify the signed-in Steam session and license without inviting anyone |
| `Quiver.exe --lobby-check` | Create a private two-seat Steam lobby, verify metadata, then lock and leave without sending an invite |
| `Quiver.exe --loopback-check` | Send 120 synthetic controller samples to the same Steam account and check their order and contents |

Run `./build.ps1 -Simulation` for offline checks of host swaps, keyboard changes and packet timing. The build folders are `Quiver-v1.0.0` for release, `test-sim` for simulations and `test-bin` for game probes.

For an integration test, close the game, run `./build.ps1 -Probe`, then `./tests/run-pair.ps1 -Mode quest -Frames 1450` from the source folder. Modes are `quest`, `dark`, `versus` and `controls`. This starts two muted, licensed game processes on one Windows computer. A named pipe carries each frame in place of Steam P2P. The probe supplies test inputs, checks the requested mode or keyboard editor, and saves logs locally. The test executable is separate from the release.

See [the test report](https://github.com/KaustubhLall/Quiver/blob/v1.0.0/TESTING.md) for observed results and the two-account test plan.

## How it works

The launcher loads a verified copy of the installed assembly into memory through Mono.Cecil. Hooks provide two virtual XNA controllers, a shared random seed, consistent simulation timing, a separate random stream for rendering, and deterministic batches during level loading.

Steam channel 23 carries reliable setup messages. After both games load, the host discards the warmup and measures 11 round trips. It estimates one-way travel from half the 90th percentile plus 6 ms, rounded up to whole 60 Hz frames. Both players acknowledge the same delay before play.

Channel 24 carries recent numbered controller samples. Each packet includes an 8-byte lobby identifier and up to twice the agreed delay plus two 22-byte samples. A three-frame delay uses up to 184 bytes per tick before Steam overhead. Later packets can fill gaps. A blocked player resends the recent samples approximately every 17 ms. Both sides require the same input pair before advancing and check a partial fingerprint of the scene, players and random generator creation count. This catches some divergences and cannot prove every entity agrees.

For a separate rollback-based project focused on competitive play, see [TF.EX](https://github.com/Fcornaire/TF.EX). Quiver does not depend on or bundle TF.EX or FortRise.
