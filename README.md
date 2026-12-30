# Quiver Quest for TF.EX

**0.1.0-beta.1 • Windows x64 • Untested online**

Two friends can try a private Quest room on Sacred Ground at normal difficulty. Each PC runs its own installed copy of TowerFall Ascension. This experimental FortRise mod adds **Quest Preview** to the TF.EX Netplay mode list.

[Download the beta](https://github.com/KaustubhLall/Quiver/releases/download/quest-v0.1.0-beta.1/Quiver-Quest-TFEX-v0.1.0-beta.1-win-x64.zip) · [Release notes](https://github.com/KaustubhLall/Quiver/releases/tag/quest-v0.1.0-beta.1) · [Verify your download](VERIFY.md) · [Standalone Quiver v1.0.0](https://github.com/KaustubhLall/Quiver/releases/tag/v1.0.0)

## Playtest

Both players need Steam, the supported Windows build of TowerFall Ascension, Dark World DLC and around 1 GB free. Use the same ZIP and start with a fresh folder outside Steam. Open **Play Quiver Quest.cmd**. On first launch, setup checks the official downloads, prepares a separate game copy and starts a fresh save. Existing installations are left alone. Steam achievements may still be active.

| Host | Guest |
| --- | --- |
| Netplay → Private → Create | Netplay → Private → Join |
| Select Quest Preview for two players. Leave variants, series and spectators off. | Enter the private code. Each PC should have one local player. |
| Choose different archers and ready up. | Compare the first ghost spawns and try a revive. |

The ordinary Co-op menu starts a local game. Use a trusted private room. [Read the setup and troubleshooting guide](coop/playtest/README.txt) before testing.

## Scope and status

A fresh Windows installation reached the main menu and registered Quest Preview. Two scripted game instances on the same machine agreed on 231 sampled comparisons over 4,600 updates with simulated network delay. Real matchmaking, two PCs, physical controllers, completion, retry and disconnects still need testing. Keep the logs from both machines before restarting if you hit a problem.

GGRS transports ordered inputs. Quest waits for both inputs, so you may notice delay or stalls. This beta has no full campaign rollback, shared progress, four-player support, other towers or Dark World campaign. It requires the DLC for the TF.EX setup.

## Development

The beta lives under [coop/](coop/README.md). Its assembly and manifest identify version 0.1.0. Use the full beta tag and ZIP hash to distinguish builds. The root build script, src, tests, TESTING.md and KNOWN_ISSUES.md belong to the original standalone launcher on [main](https://github.com/KaustubhLall/Quiver/tree/main).

This is an independent project. Thanks to the [FortRise](https://github.com/FortRise/FortRise), [TF.EX](https://github.com/Fcornaire/TF.EX) and [GGRS FFI](https://github.com/Fcornaire/ggrs-ffi) teams. The download contains Quiver code, setup and instructions. It excludes game files and third-party mod binaries.
