# Quiver Quest for TF.EX

[![CodeQL](https://github.com/KaustubhLall/Quiver/actions/workflows/codeql.yml/badge.svg?branch=quest-beta&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/codeql.yml?query=branch%3Aquest-beta+event%3Apush) [![Dependency audit](https://github.com/KaustubhLall/Quiver/actions/workflows/dependencies.yml/badge.svg?branch=quest-beta&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/dependencies.yml?query=branch%3Aquest-beta+event%3Apush) [![Regression and scripts](https://github.com/KaustubhLall/Quiver/actions/workflows/quality.yml/badge.svg?branch=quest-beta&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/quality.yml?query=branch%3Aquest-beta+event%3Apush) [![Malware and signatures](https://github.com/KaustubhLall/Quiver/actions/workflows/release-audit.yml/badge.svg?branch=quest-beta&event=push)](https://github.com/KaustubhLall/Quiver/actions/workflows/release-audit.yml?query=branch%3Aquest-beta+event%3Apush) [![Repository OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/KaustubhLall/Quiver/badge)](https://scorecard.dev/viewer/?uri=github.com/KaustubhLall/Quiver)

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

## Download checks

[Signature instructions](VERIFY.md) · [CycloneDX inventory](https://github.com/KaustubhLall/Quiver/releases/download/quest-v0.1.0-beta.1/quest-v0.1.0-beta.1.cdx.json) · [Security policy](SECURITY.md) · [Report a vulnerability](https://github.com/KaustubhLall/Quiver/security/advisories/new)

The first four badges show the latest push checks on `quest-beta`. OpenSSF Scorecard covers the whole repository. The release check downloads `Quiver-Quest-TFEX-v0.1.0-beta.1-win-x64.zip`, verifies its Sigstore signature and the signature of the mod DLL, checks its contents, and runs ClamAV on the release and pinned downloads. [Weekly checks](https://github.com/KaustubhLall/Quiver/actions/workflows/weekly.yml) cover both editions. Tests simulate inputs and network conditions. They do not establish that a live game will stay in sync.

[ClamAV beta scan](https://github.com/KaustubhLall/Quiver/actions/runs/52836308513) and Microsoft Defender (definitions 1.469.44.0) reported no threats in the release and pinned downloads on December 30, 2026. [Look up this ZIP by SHA-256 on VirusTotal](https://www.virustotal.com/gui/file/32e3b8fc43ef090708df13ba4d907b38e798d6036c0d385d9295868fd52f920a). A report may be unavailable. This link does not submit the file.

## Development

The beta lives under [coop/](coop/README.md). Its assembly and manifest identify version 0.1.0. Use the full beta tag and ZIP hash to distinguish builds. The root build script, src, tests, TESTING.md and KNOWN_ISSUES.md belong to the original standalone launcher on [main](https://github.com/KaustubhLall/Quiver/tree/main).

This is an independent project. Thanks to the [FortRise](https://github.com/FortRise/FortRise), [TF.EX](https://github.com/Fcornaire/TF.EX) and [GGRS FFI](https://github.com/Fcornaire/ggrs-ffi) teams. The download contains Quiver code, setup and instructions. It excludes game files and third-party mod binaries.
