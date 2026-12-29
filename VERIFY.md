# Verify the Quiver 0.1.0 preview

[Download the release](https://github.com/KaustubhLall/Quiver/releases/tag/v0.1.0) from this repository. The **ZIP** and the **Quiver.exe inside it** each have a detached [Sigstore signature](https://github.com/sigstore/cosign#identity-based-blob-signing-and-verification). The [signing job](https://github.com/KaustubhLall/Quiver/actions/runs/52636346125) checked the exact reviewed hashes, signed those bytes, then verified the resulting bundles. The workflow signs a locally built release. It does not independently reproduce the build.

These signatures identify the GitHub workflow that signed the files. The EXE lacks a Windows Authenticode publisher signature, so Windows can display an unknown-publisher warning. No trust-store changes or administrator privileges are required by the mod.

## Verify before running

Download the Windows ZIP and both matching `.sigstore.json` files into the same directory. Install [Cosign](https://docs.sigstore.dev/cosign/system_config/installation/) separately. Run the following in PowerShell from that directory. Use an empty destination for extraction.

```powershell
$identity = 'https://github.com/KaustubhLall/Quiver/.github/workflows/sign.yml@refs/heads/main'
$issuer = 'https://token.actions.githubusercontent.com'
$zip = 'Quiver-v0.1.0-win-x86.zip'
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
| Quiver-v0.1.0-win-x86.zip | `56a702979ca268e53ac68247dcd78caef767bda9772f6307e9bf481dca370a9f` |
| Quiver.exe | `2c1e178314f733a2d50c4062513316fce68f7283668dfc27b62f51876e152520` |
| Mono.Cecil.dll | `c41bdb9ffd3c5f6e17d2382c1012d73703e035e3f1100245fdd4e08c8dc6eb5b` |

Use `Get-FileHash -Algorithm SHA256 .\Quiver-v0.1.0-win-x86.zip` to check the download for accidental changes.

## Security checks on December 29, 2026

- Microsoft Defender with security intelligence version 1.469.20.0 scanned the release ZIP and the extracted folder and reported no threats. The downloaded ZIP matched the original bytes.
- The bundled third-party library is [Mono.Cecil 0.11.6](https://www.nuget.org/packages/Mono.Cecil/0.11.6). Its NuGet repository signature verified. The Windows build uses the net40 DLL from the pinned package.
- [OSV](https://docs.osv.dev/post-v1-query/) and [GitHub Global Security Advisories](https://docs.github.com/en/rest/security-advisories/global-advisories) returned zero matching NuGet advisories for Mono.Cecil 0.11.6. The same name/version queries for the game-provided Steamworks.NET 7.0.0, SharpDX 2.6.0 and SharpDX.DirectInput 2.6.0 returned zero matches. Those assembly names and versions are hints only. They do not prove the identity or safety of the installed game libraries.
- The [repeatable advisory check](tests/check-advisories.ps1) sends only package names and versions. It does not upload game or mod files. The two advisory sources can overlap.

These checks have limited scope. They cannot rule out new vulnerabilities, defects in Quiver, or issues in the operating system, XNA, Steam, native DLLs or the installed game. Only connect to a trusted friend.
