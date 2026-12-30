# Verify Quiver Quest for TF.EX 0.1.0-beta.1

[Release assets](https://github.com/KaustubhLall/Quiver/releases/tag/quest-v0.1.0-beta.1) · [Signing workflow](.github/workflows/sign.yml) · [First-run setup](coop/playtest/Setup.ps1)

## Check the download

Download the named ZIP, both .sigstore.json bundles and SHA256SUMS.txt into a clean folder. Use the ZIP under Assets. GitHub's generated source archives do not include the compiled mod. Before opening the launcher, run these PowerShell commands in that folder with [Cosign](https://docs.sigstore.dev/cosign/system_config/installation/) 3.x available.

```powershell
$ErrorActionPreference = 'Stop'
$zip = 'Quiver-Quest-TFEX-v0.1.0-beta.1-win-x64.zip'
$identity = 'https://github.com/KaustubhLall/Quiver/.github/workflows/sign.yml@refs/heads/quest-beta'
$issuer = 'https://token.actions.githubusercontent.com'
if ((Get-FileHash -LiteralPath $zip).Hash -ne '32e3b8fc43ef090708df13ba4d907b38e798d6036c0d385d9295868fd52f920a') { throw 'ZIP hash mismatch' }
cosign verify-blob --bundle "$zip.sigstore.json" --certificate-identity $identity --certificate-oidc-issuer $issuer $zip
if ($LASTEXITCODE) { throw 'ZIP signature failed' }
if (Test-Path .\QuestBeta) { throw 'Use an empty folder' }
Expand-Archive -LiteralPath $zip -DestinationPath .\QuestBeta
$dll = '.\QuestBeta\QuiverCoop\QuiverCoop.dll'
if ((Get-FileHash -LiteralPath $dll).Hash -ne '0d6daaac3135cbb0dd0b7715424f1138a16a9b7304e00ec002385b779083fbc3') { throw 'Mod hash mismatch' }
cosign verify-blob --bundle QuiverCoop.dll.sigstore.json --certificate-identity $identity --certificate-oidc-issuer $issuer $dll
if ($LASTEXITCODE) { throw 'Mod signature failed' }
```

The detached signatures tie the ZIP and mod DLL to the repository's GitHub Actions workflow. The ZIP signature covers the launcher and setup script inside it. There is no Windows Authenticode certificate. A matching signature or clean scan cannot guarantee safety. Keep your security controls enabled. Stop if any check fails.

## First-run downloads

Setup checks SHA-256 before extracting each archive. It checks the original library hashes before updating all three copies under TF.EX, TF.Replay and TF.State in the new installation. It does not replace libraries in a pre-existing installation.

| Source | Expected SHA-256 |
| --- | --- |
| [FortRise 5.5.2](https://github.com/FortRise/FortRise/releases/tag/5.5.2) | `ac6cb3f8be17bbcbb5cbbc171f6444727e9b57a8ed95e163b888d1040a63a5a7` |
| [TF.EX 0.38.0](https://github.com/Fcornaire/TF.EX/releases/tag/v0.38.0) | `27e680de42bfa5b9cb944e692e65e924acba57389bd7db5063b2dd6f279244dd` |
| [MessagePack 2.5.303](https://www.nuget.org/packages/MessagePack/2.5.303) | `19aca311c55a6a2a41f5a14ec7e1834fd207ba2d1b22cf7f7611d386453e09cd` |
| [MessagePack.Annotations 2.5.303](https://www.nuget.org/packages/MessagePack.Annotations/2.5.303) | `ca376151a17a467fc38c5002757b794b12eb9942a750ae0372750d64b42a621d` |

## Checks on December 30, 2026

- Microsoft Defender with security intelligence 1.469.44.0 reported no threats for the release ZIP, its extracted contents and the four download archives. The scan ran locally with remediation disabled.
- The original TF.EX archive includes MessagePack 2.5.302, which matches [CVE-2026-92707](https://github.com/advisories/GHSA-qhrr-8q5h-9q3h). The advisory concerns denial of service during certain deserialization operations. No claim is made about exposure in TF.EX. The beta setup uses 2.5.303 before first launch. Both NuGet package signatures verified with the .NET SDK. Do not copy the mod into a stock 0.38.0 installation.
- The [advisory check](coop/check-advisories.ps1) returned zero matches from OSV and GitHub Advisory Database for the nine package name/version pairs checked after that change. These queries send version labels only. The installed game's assembly names and versions are hints. This check does not identify every dependency or cover the complete native stack.
- No independent security audit or public multiplayer testing has taken place. Use a trusted private room. Remove account details and room codes from logs before sharing.

## GitHub inventory verification

Download [quest-v0.1.0-beta.1.cdx.json](https://github.com/KaustubhLall/Quiver/releases/download/quest-v0.1.0-beta.1/quest-v0.1.0-beta.1.cdx.json) alongside the ZIP. With GitHub CLI installed, run these commands from the download folder.

```powershell
gh attestation verify Quiver-Quest-TFEX-v0.1.0-beta.1-win-x64.zip -R KaustubhLall/Quiver --signer-workflow KaustubhLall/Quiver/.github/workflows/release-audit.yml --predicate-type https://cyclonedx.org/bom
gh attestation verify quest-v0.1.0-beta.1.cdx.json -R KaustubhLall/Quiver --signer-workflow KaustubhLall/Quiver/.github/workflows/release-audit.yml
```

The first command verifies the inventory associated with the signed release. The second verifies how GitHub Actions generated the inventory file. The Quiver binaries were compiled locally using the installed game libraries. For the ZIP and executable code, use the separate Cosign checks above. The [security policy](SECURITY.md) explains the coverage limits.
