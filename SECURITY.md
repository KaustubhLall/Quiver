# Quiver security

Report suspected vulnerabilities through [GitHub's private reporting form](https://github.com/KaustubhLall/Quiver/security/advisories/new). Include the branch, release tag, OS, affected component and impact. Keep Steam identities, room codes, saves and personal paths private. Never attach game files. Use public issues for ordinary gameplay bugs with redacted logs.

## Scope

The current [standalone release](https://github.com/KaustubhLall/Quiver/releases/tag/v1.0.0) and [Quest beta](https://github.com/KaustubhLall/Quiver/releases/tag/quest-v0.1.0-beta.1) have separate hashes, signing identities and inventories. Only play with a trusted friend. Each person needs their own copy of the game. The TF.EX beta requires the DLC and remains untested on two PCs.

## Before you play

Follow [the signature guide](VERIFY.md). Compare both SHA-256 digests and verify the Sigstore signatures with the exact workflow identity for that release. Keep Windows security features enabled. The downloads have no Windows Authenticode signature. Stop on any mismatch.

## Coverage

- Each protected branch runs CodeQL on C# and GitHub Actions, PSScriptAnalyzer on PowerShell, actionlint and Zizmor on workflows, and offline regression tests using simulated game interfaces. CodeQL uses no-build extraction. Missing game assemblies limit type resolution.
- OSV and GitHub advisory checks cover the [declared package versions](security/dependencies.json). A scheduled job refreshes both branches weekly. Dependabot monitors workflow dependencies, and private reports are enabled.
- The release audit verifies both Cosign bundles, the ZIP and binary hashes, the file list and pinned downloads. ClamAV scans the release and verified archives without running mod or game code. A scanner error or an outdated database fails the job. Local Defender checks are separately documented.
- CycloneDX inventories list distributed files and selected dependencies. Native and transitive coverage is partial. An SBOM attestation associates that inventory with the ZIP. Provenance applies to generation of the inventory. The original binaries were built locally with licensed dependencies.
- A passing run describes the files, tools and time shown in that run. It cannot guarantee safety or real-world gameplay. Scorecard measures repository practices and is shared across branches.

## Maintainers

Update the release tag, hashes, allowed files, package versions and download pins in `security/dependencies.json` when preparing a release. Keep the corresponding advisory script and signing workflow in sync. Scan the release folder and downloaded archives locally with Defender. Use the branch's draft-only signing workflow. After publication, dispatch **Malware and signatures** on the release branch with **attest** enabled, check the run, and attach its exact CycloneDX JSON to the release. Preserve previous inventories alongside their signed assets.
