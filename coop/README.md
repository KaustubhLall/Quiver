# Quiver Quest for TF.EX 0.1.0-beta.1

This experimental managed FortRise mod registers Quest Preview through TF.EX. It is a separate two-player build for normal Sacred Ground. See [playtest instructions](playtest/README.txt) for installation and limits.

## How it works

- The FortRise entry point loads a small integration assembly against the running TF.EX instance. A separate assembly keeps TF.EX types out of FortRise's initial module discovery. The preview uses several version-specific internal hooks. Use FortRise 5.5.2 and TF.EX 0.38.0.
- A private two-person session selects Quest's tower system while retaining the registered Netplay mode. The TF.EX spawn callback starts the native Quest round once both seats are established. The quick start avoids waiting for independent local tutorial confirmations.
- GGRS carries controller inputs. The high bits of the arrow button field number each sample. The low bit keeps the original action. The receiver strips the number, ignores repeats from prediction, stages incoming samples and commits each pair exactly once in sequence. Both PCs must run this same mod. The preview expects one local player per machine and no spectators.
- Replay of network inputs only restores the transport cursor. It never restores the campaign. Do not enable predictive gameplay until Quest controller, enemies, drops and pending timers have explicit coverage. GGRS transport checksums cannot establish full Quest state agreement.
- Per-group and chest shuffles use session-seeded random sources. TF.State supplies gameplay randomness during level updates. The setup makes a separate game directory, without copying the main save. The preview does not merge saves or progress across PCs.

## Local development

From the Quiver root, use PowerShell 7 and the .NET 10 SDK. Steam needs the supported Windows installation and Dark World. Keep both game instances off when building.

1. Prepare two fresh test roots with the setup script and different Target paths under local. The names used by the build are local/coop-host and local/coop-guest. Use the same cache for both. The setup downloads the matching GitHub and NuGet packages and upgrades MessagePack to 2.5.303 in the fresh copies. From the repository root run the following commands in PowerShell.

   ```powershell
   New-Item -ItemType Directory -Force -Path tools,local | Out-Null
   foreach ($side in 'host','guest') {
       & ./coop/playtest/Setup.ps1 -Target "$PWD/local/coop-$side" -Cache "$PWD/local/downloads"
   }
   ```

   Let FortRise start once inside the isolated host root to create its patched assembly, then close it.
2. Run ./coop/build.ps1 with the optional Sdk parameter pointing at dotnet.exe. It compiles the bridge and loader, then copies the mod and manifest to both test roots and the staging folder.
3. Run ./coop/test-pair.ps1 -HalfRtt 32 -Ticks 4600 -Timeout 55. This launches two hidden local sessions, a loopback-only delay relay when requested and a private lobby fixture. It checks paired samples and writes per-run files under evidence. It needs Steam running. Do not use this probe with an active game.
4. To stage a newly versioned package, update the versions, build, and use ./coop/package.ps1. Only original code and the manifest, instructions and setup tools go in the ZIP. Never package installed game directories, downloaded third-party binaries, save data or logs.

## Release boundary

The test calls the TF.EX local GGRS path and injects scripted controller samples at the transport boundary. Actual server matchmaking, user input devices, room codes, complete towers, recovery and other modes still need independent verification. Logs can include account identifiers. Review before sharing.
