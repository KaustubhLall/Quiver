# Verify Quiver v1.0.0

[Download the release](https://github.com/KaustubhLall/Quiver/releases/tag/v1.0.0) from this repository. Verify the **ZIP** and the **Quiver.exe inside it** with their detached [Sigstore signatures](https://github.com/sigstore/cosign#identity-based-blob-signing-and-verification). The [signing workflow](https://github.com/KaustubhLall/Quiver/actions/workflows/sign.yml) checks the reviewed hashes, signs those bytes, then verifies both bundles. This process signs a locally built release. It does not independently reproduce the build. Only run the download after both bundles verify.

For earlier previews, see the [0.1.1 verification guide](https://github.com/KaustubhLall/Quiver/blob/v0.1.1/VERIFY.md) or [0.1.0 verification guide](https://github.com/KaustubhLall/Quiver/blob/614c81272c38c713c9100c23a1adb0fcc31d081d/VERIFY.md).

These signatures identify the GitHub workflow that signed the files. The EXE lacks a Windows Authenticode publisher signature, so Windows can display an unknown-publisher warning. No trust-store changes or administrator privileges are required by the mod.

## Verify before running

Download the Windows ZIP and both matching `.sigstore.json` files into the same directory. Install [Cosign](https://docs.sigstore.dev/cosign/system_config/installation/) separately. Run the following in PowerShell from that directory. Use an empty destination for extraction.

```powershell
$identity = 'https://github.com/KaustubhLall/Quiver/.github/workflows/sign.yml@refs/heads/main'
$issuer = 'https://token.actions.githubusercontent.com'
$zip = 'Quiver-v1.0.0-win-x86.zip'
cosign verify-blob --bundle "$zip.sigstore.json" --certificate-identity $identity --certificate-oidc-issuer $issuer $zip
if ($LASTEXITCODE) { throw 'ZIP verification failed' }
Expand-Archive -LiteralPath $zip -DestinationPath .\Quiver-v1-check
cosign verify-blob --bundle .\Quiver.exe.sigstore.json --certificate-identity $identity --certificate-oidc-issuer $issuer .\Quiver-v1-check\Quiver.exe
if ($LASTEXITCODE) { throw 'Launcher verification failed' }
```

Both commands should report **Verified OK**. If a check fails, stop and investigate. Do not run the file. The ZIP signature also covers the packaged dependency and documents.

## Published SHA-256 values

| File | SHA-256 |
| --- | --- |
| Quiver-v1.0.0-win-x86.zip | `b513cfda1e574fca8b52dc21180c3938944b8b7117bc4ca7b0cbfb7b0f28dede` |
| Quiver.exe | `2ab912d55e0645907ce8c338cceae795905e99ccadafbc12fe3ece5af23a9c00` |
| Mono.Cecil.dll | `c41bdb9ffd3c5f6e17d2382c1012d73703e035e3f1100245fdd4e08c8dc6eb5b` |

Use `Get-FileHash -Algorithm SHA256 .\Quiver-v1.0.0-win-x86.zip` to check the download for accidental changes.

## Security checks on December 29, 2026

- Microsoft Defender with security intelligence version 1.469.20.0 scanned the release ZIP and the extracted folder and reported no threats.
- The bundled third-party library is [Mono.Cecil 0.11.6](https://www.nuget.org/packages/Mono.Cecil/0.11.6). Its NuGet repository signature verified. The Windows build uses the net40 DLL from the pinned package.
- [OSV](https://docs.osv.dev/post-v1-query/) and [GitHub Global Security Advisories](https://docs.github.com/en/rest/security-advisories/global-advisories) returned zero matching NuGet advisories for Mono.Cecil 0.11.6. The same name/version queries for the game-provided Steamworks.NET 7.0.0, SharpDX 2.6.0 and SharpDX.DirectInput 2.6.0 returned zero matches. Those assembly names and versions are hints only. They do not prove the identity or safety of the installed game libraries.
- The [repeatable advisory check](tests/check-advisories.ps1) sends only package names and versions. It does not upload game or mod files. The two advisory sources can overlap.

These checks have limited scope. They cannot rule out new vulnerabilities, defects in Quiver, or issues in the operating system, XNA, Steam, native DLLs or the installed game. Only connect to a trusted friend.

## GitHub inventory verification

Download [v1.0.0.cdx.json](https://github.com/KaustubhLall/Quiver/releases/download/v1.0.0/v1.0.0.cdx.json) alongside the ZIP. With GitHub CLI installed, run these commands from the download folder.

```powershell
gh attestation verify Quiver-v1.0.0-win-x86.zip -R KaustubhLall/Quiver --signer-workflow KaustubhLall/Quiver/.github/workflows/release-audit.yml --predicate-type https://cyclonedx.org/bom
gh attestation verify v1.0.0.cdx.json -R KaustubhLall/Quiver --signer-workflow KaustubhLall/Quiver/.github/workflows/release-audit.yml
```

The first command verifies the inventory associated with the signed release. The second verifies how GitHub Actions generated the inventory file. The Quiver binaries were compiled locally using the installed game libraries. For the ZIP and executable code, use the separate Cosign checks above. The [security policy](SECURITY.md) explains the coverage limits.
