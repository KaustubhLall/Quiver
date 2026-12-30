# Quiver v1.0.0 · Known issues and troubleshooting

Use the same [Windows release](https://github.com/KaustubhLall/Quiver/releases/tag/v1.0.0) on both PCs. **Before restarting or running a diagnostic, copy Quiver.log from each launcher folder.** Every launch replaces the previous log.

## Symptoms and workarounds

| Symptom | What to try |
| --- | --- |
| The guest never sees the invite or the Steam overlay stays closed | Start Quiver on the guest PC first. Select **J** and the host's name, then wait for the invite prompt. The host can now type **INVITE**. Paste the current numeric lobby ID into the guest launcher if Steam misses the callback. Keep the ID private. |
| The lobby expired, reports the wrong owner or refuses entry | Check that both accounts are Steam friends and online. The host waits up to two minutes. Close both launchers and create a new lobby. An old invitation can point at a closed lobby. |
| Quiver cannot find TowerFall or rejects the executable | Launch the unmodified Steam game once, close it and check the installation path. Only Windows build **27632138** is supported. Back up any existing mods before using Steam's file verification. A newer Steam build may require a Quiver update. |
| Dark World is missing | Both accounts need the DLC licensed and installed. The lobby uses the content both players have. |
| Controls feel late even while movement is smooth | Quiver delays both inputs by 2–6 frames. See **Agreed input delay** in the log. Close bandwidth-heavy transfers before reconnecting. The delay is selected once at startup. |
| A match pauses, stutters or ends after a network interruption | Recent inputs help cover missing packets. A longer interruption can block both players. Compare receive times, draw gaps and route on both PCs. If the launcher times out, restart both copies. There is no reconnect into a running match. |
| “Game states diverged” | Both games have stopped using the same sampled state. Save both logs and report the first frame and stage. Check versions, DLC and other mods, then start a fresh session. There is no automatic resync. |
| A controller seems inactive | Quiver reads the first XInput device on each PC. Connect the intended pad first, check the Steam Input layout and unplug extra pads. The keyboard works as a fallback. Keep the game focused. |
| You are stuck waiting for a keyboard binding | Escape or controller B cancels the pending edit. Press it again to leave the shared screen. Up and Down select a row, Enter starts capture, Backspace restores defaults outside capture. F12 quits. The stock keyboard screen in v0.1.0 could trap both players. Upgrade both PCs. |
| A key moved to another action | Assigning an occupied key swaps those two bindings. Keyboard settings are local to the Windows user. The other person can leave the shared menu before you finish editing. |
| A setting changed after switching hosts | Volume, fullscreen, effects, replay choices and other shared options travel with the pair. The copy with the higher settings revision wins. Ties use the host's copy. Keyboard bindings remain local. |
| Progress is missing | Check the two Steam accounts, wait for stage results before exiting and check for write warnings. A new pair starts fresh. v0.1.0 never wrote a save. Quiver cannot resume an unfinished round or import the regular game save. |

## Profile recovery

Quiver keeps one profile for the same two Steam accounts on both computers. Earned flags merge, so clearing progress on one PC alone may be undone at the next connection. Only play with a friend you trust.

1. Close Quiver on both PCs. Copy each computer's entire `%LOCALAPPDATA%\Quiver` folder to a safe location.
2. A valid `.qvp.bak` can recover a missing or damaged primary file automatically. It holds one previous write. A damaged primary may be renamed with a `.bad` suffix.
3. If the affected pair still cannot connect and the friend has a known-good copy, move only that pair's damaged `.qvp` and `.qvp.bak` out of the folder on the affected PC. Keep the originals. If you cannot identify the pair, stop before moving files.
4. Reconnect with the same friend. The healthy copy supplies the shared progress. If neither PC has a usable copy, restore an earlier backup. Leave TowerFall's own save files alone.

## Possible issues and test gaps

- **Controller disconnects and rumble.** The two virtual pads stay connected. An unplugged pad may simply stop responding. Rumble may target a different local device on the guest PC. Leave vibration off if this happens.
- **Window focus.** Switching apps sends neutral controls. Pause before switching. Launching two copies from one Windows account can also make them compete for the same files.
- **Network and rendering.** A relay, highly uneven transit times or different refresh rates may produce uneven delays. The route label alone cannot tell you the cause. The state check covers selected fields and may miss a difference in an enemy, item or projectile.
- **Progress boundaries.** Trials, partial yellow-gem collections, Versus unlock counters, Steam achievements and normal game saves are outside the paired profile. The backup cannot reconstruct progress that was never written.
- **Coverage.** Full campaigns, every item combination, mixed-DLC pairs, all controller layouts and all network paths have not been exhaustively tested. See [test coverage](https://github.com/KaustubhLall/Quiver/blob/v1.0.0/TESTING.md).

## Report a reproducible problem

[Open a GitHub issue](https://github.com/KaustubhLall/Quiver/issues/new/choose). Include the Quiver version, Windows version, Steam game build, mode, stage, host or guest role, controller type, and exact steps. For timing issues include whether movement stayed smooth and a few matching frame or timing lines from each log. Remove usernames, local paths, Steam IDs, lobby IDs and addresses. Do not upload saves, game files, full console screenshots or private invitations.
