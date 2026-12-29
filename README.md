# Quiver

An experimental two-player netplay launcher for the Windows Steam version of **TowerFall Ascension**. Each player runs the game locally. A private Steam lobby connects two friends and the mod exchanges controller samples, with no video stream or separate matchmaking service.

This is an unofficial project. You need your own licensed Steam installation. No game executable, art, music, Steam binaries or decompiled game files are included.

[Download the Windows preview](https://github.com/KaustubhLall/Quiver/releases/tag/v0.1.0) · [Verify signatures and scan results](VERIFY.md) · [Interactive timing model](https://kaustubh-lall.dev/projects/quiver/)

## Play with a friend

1. On **both PCs**, launch TowerFall normally once through Steam, then exit the game. Stay signed in to Steam online. Both players must be Steam friends.
2. Download the same Windows ZIP from [Releases](https://github.com/KaustubhLall/Quiver/releases), extract it into its own writable folder, and run **Quiver.exe**. Keep the other files beside the launcher. No administrator access is needed.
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

## Scope of this preview

- Supports Steam Windows build **27632138** (game version 1.3.3.3) with XNA 4 and .NET Framework 4.5 or newer. It checks the game and Steam library hashes and requires a logged-in account with the game license. Dark World is available only when both players have it installed and licensed.
- **Progress is session-only.** Both games start with fresh matching settings. The mod leaves the installed game files alone, disables the normal save coroutine and isolates gameplay stats and achievements. Do not put it in the game folder.
- Five frames of input delay at 60 Hz add about 83 ms. Late input stalls the simulation. A disagreement in sampled game state ends the session. There is no rollback, mid-game joining or automatic resync.
- Use the stock levels. Workshop, editor, simultaneous mods and more than two players are outside this preview. Local testing cannot establish cross-PC determinism, invite delivery or network quality.
- Use this with a trusted Steam friend. The game ships the legacy [Steam P2P API](https://partner.steamgames.com/doc/api/isteamnetworking), which can establish a direct connection or use a relay. Never post private lobby IDs. Quiver has no telemetry service. Review the local Quiver.log for troubleshooting and remove personal paths before sharing it.

## Build and verify

On Windows with PowerShell and the Steam game installed, run `./build.ps1` from the project folder. For a different game library pass `-GameDir 'D:\SteamLibrary\steamapps\common\TowerFall'`. The script fetches a fixed [Mono.Cecil](https://github.com/jbevain/cecil) package from NuGet, verifies its SHA-256 and compiles an x86 launcher using the .NET Framework compiler. Its MIT license is included.

| Command from the build folder | Effect |
| --- | --- |
| `Quiver.exe --check` | Verify the supported game, in-memory hooks, paired input queues and malformed packet handling offline |
| `Quiver.exe --steam-check` | Verify the signed-in Steam session and license without inviting anyone |
| `Quiver.exe --lobby-check` | Create a private two-seat Steam lobby, verify metadata, then lock and leave without sending an invite |
| `Quiver.exe --loopback-check` | Send 120 synthetic controller samples to the same Steam account and check their order and contents |

For an integration test, close the game, run `./build.ps1 -Probe`, then `./tests/run-pair.ps1 -Mode quest -Frames 1950` from the source folder. Modes are `quest`, `dark` and `versus`. This starts two muted, licensed game processes on one Windows computer. A named pipe carries each frame in place of Steam P2P. The probe supplies test inputs, checks round type and simultaneous player presence, and saves logs locally. The test executable is separate from the release.

See [the test report](TESTING.md) for observed results and the two-account test plan.

## How it works

The launcher loads a verified copy of the installed assembly into memory through Mono.Cecil. Hooks provide two virtual XNA controllers, a shared random seed, consistent simulation timing, a separate random stream for rendering, and deterministic batches during level loading. Each peer sends one 22-byte input sample plus an 8-byte lobby identifier per tick, before Steam overhead. The sample includes a sequence number and a partial fingerprint of the scene, players and random generator creation count. Both sides wait for the same pair of inputs before advancing. This catches some divergences and cannot prove every entity agrees.

For a separate rollback-based project focused on competitive play, see [TF.EX](https://github.com/Fcornaire/TF.EX). Quiver does not depend on or bundle TF.EX or FortRise.
