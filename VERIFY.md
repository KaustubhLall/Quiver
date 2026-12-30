# Verify the Quiver 0.1.1 preview

[Download the release](https://github.com/KaustubhLall/Quiver/releases/tag/v0.1.1) from this repository. Verify the **ZIP** and the **Quiver.exe inside it** with their detached [Sigstore signatures](https://github.com/sigstore/cosign#identity-based-blob-signing-and-verification). The [signing workflow](https://github.com/KaustubhLall/Quiver/actions/workflows/sign.yml) checks the reviewed hashes, signs those bytes, then verifies both bundles. This process signs a locally built release. It does not independently reproduce the build. If the bundles are missing, wait for the signing job before running the download.

For the previous version, use the [0.1.0 verification instructions](https://github.com/KaustubhLall/Quiver/blob/614c81272c38c713c9100c23a1adb0fcc31d081d/VERIFY.md).

These signatures identify the GitHub workflow that signed the files. The EXE lacks a Windows Authenticode publisher signature, so Windows can display an unknown-publisher warning. No trust-store changes or administrator privileges are required by the mod.

## Verify before running

Download the Windows ZIP and both matching `.sigstore.json` files into the same directory. Install [Cosign](https://docs.sigstore.dev/cosign/system_config/installation/) separately. Run the following in PowerShell from that directory. Use an empty destination for extraction.

```powershell
$identity = 'https://github.com/KaustubhLall/Quiver/.github/workflows/sign.yml@refs/heads/main'
$issuer = 'https://token.actions.githubusercontent.com'
$zip = 'Quiver-v0.1.1-win-x86.zip'
cosign verify-blob --bundle "$zip.sigstore.json" --certificate-identity $identity --certificate-oidc-issuer $issuer $zip
if ($LASTEXITCODE) { throw 'ZIP verification failed' }
Expand-Archive -LiteralPath $zip -DestinationPath .\Quiver-preview
cosign verify-blob --bundle .\Quiver.exe.sigstore.json --certificate-identity $identity --certificate-oidc-issuer $issuer .\Quiver-preview\Quiver.exe
if ($LASTEXITCODE) { throw 'Launcher verification failed' }
```

Both commands should report **Verified OK**. If a check fails, stop and investigate. Do not run the file. The ZIP signature also covers the packaged dependency and documents.

## Published SHA-256 values

| File | SHA-256 |
| --- | --- |
| Quiver-v0.1.1-win-x86.zip | `d0533bd2b2c71f1b9a977489caef4de957d0e443da270088ef17bda8c2b30532` |
| Quiver.exe | `0a820f7a9e6efbc72940c9e7d862765334541550cdd9163b62e4bb6fd58d8598` |
| Mono.Cecil.dll | `c41bdb9ffd3c5f6e17d2382c1012d73703e035e3f1100245fdd4e08c8dc6eb5b` |

Use `Get-FileHash -Algorithm SHA256 .\Quiver-v0.1.1-win-x86.zip` to check the download for accidental changes.

## Security checks on December 29, 2026

- Microsoft Defender with security intelligence version 1.469.20.0 scanned the release ZIP and the extracted folder and reported no threats.
- The bundled third-party library is [Mono.Cecil 0.11.6](https://www.nuget.org/packages/Mono.Cecil/0.11.6). Its NuGet repository signature verified. The Windows build uses the net40 DLL from the pinned package.
- [OSV](https://docs.osv.dev/post-v1-query/) and [GitHub Global Security Advisories](https://docs.github.com/en/rest/security-advisories/global-advisories) returned zero matching NuGet advisories for Mono.Cecil 0.11.6. The same name/version queries for the game-provided Steamworks.NET 7.0.0, SharpDX 2.6.0 and SharpDX.DirectInput 2.6.0 returned zero matches. Those assembly names and versions are hints only. They do not prove the identity or safety of the installed game libraries.
- The [repeatable advisory check](tests/check-advisories.ps1) sends only package names and versions. It does not upload game or mod files. The two advisory sources can overlap.

These checks have limited scope. They cannot rule out new vulnerabilities, defects in Quiver, or issues in the operating system, XNA, Steam, native DLLs or the installed game. Only connect to a trusted friend.
