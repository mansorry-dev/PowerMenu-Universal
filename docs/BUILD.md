# Local build and verification

Use an interactive Windows 11 x64 desktop with .NET Framework 4.8, the Windows Runtime metadata in System32, and Windows PowerShell 5.1. No NuGet packages, accounts or network access are required. Run commands from the repository root.

```powershell
.\src\build.cmd
.\src\build.cmd test
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File tools\package.ps1
```

- The main build uses the Framework C# compiler, regenerates Lighting icons from the ICO file, packs the optional Lighting MSIX and embeds it and the GCC helper in PowerMenu.exe.
- Tests use a separate executable, sample data and local/check-* folders. The UI_TEST build omits hardware synchronization, active timers and tray setup. It captures the actual forms under docs at an internal scale of 150% and checks layout at 100%, 125% and 150%. The tests check live language changes and relaunch the test executable with an isolated single-instance event. The checks include a loopback OpenRGB protocol fixture on an ephemeral port and Fan Control command construction with temporary files. They cannot establish physical hardware compatibility.
- The package script runs both builds, verifies ZIP contents and invokes installer/build.ps1. The installer uses makecab, expand and the Windows Installer COM API. It targets LocalAppData, adds a Start menu shortcut and registers a per-user product. The package check calculates paths and file costs without executing the installation sequence.
- Release assets are the portable ZIP, MSI, matching PowerMenu-Universal-v7.1-source.zip and SHA256SUMS.txt under dist. Offer source alongside both binaries. Ignore intermediate files in local, dist/PowerMenu and src. A clean rebuild may change binary hashes.
- The installer UI is in English. Application language is independent. Before changing versions, uninstall the previous MSI. A launch condition checks for earlier MSI versions. There is no automatic removal.

## Before publishing

1. Review LICENSE (GPL-3.0-only), NOTICE.md and SECURITY.md.
2. Verify the repository in src/Updates.cs is `mansorry-dev/PowerMenu-Universal`. Never insert an access token. Use release tags such as `v7.1` or `v7.1.0`.
3. Build from a clean source tree. The automated tests exercise both setup screens with isolated settings. Also test ZIP startup and MSI installation/uninstallation as a standard user on a disposable Windows 11 profile. Verify startup, hotkeys and restoring the previous Windows plan. Check the RGB device picker and optional modules on target machines.
4. Sign the release binaries if a trusted signing certificate is available. Sign the application before packaging and the MSI before calculating the final SHA-256 file. Never commit signing credentials.
5. Review the repository file list and release notes. Do not upload personal settings, test output, backups or the entire working directory. Publishing is a separate manual decision.
6. For 7.1 use the exact tag `v7.1` and filenames `PowerMenu-Universal-v7.1.zip`, `PowerMenu-Universal-v7.1-x64.msi`, `PowerMenu-Universal-v7.1-source.zip` and `SHA256SUMS.txt`. The two READMEs link to these assets. Update both documents and the version badge when preparing a new release. Keep all four files together and check the hashes after downloading them.

The optional update client reads the [latest release endpoint](https://docs.github.com/en/rest/releases/releases#get-the-latest-release). It accepts numeric versions, rejects drafts and prereleases, and derives the Releases page from the repository setting. The lighting picker uses [LampArray](https://learn.microsoft.com/en-us/uwp/api/windows.devices.lights.lamparray). Windows fallback figures use the busiest available GPU engine. See [Microsoft's GPU engine overview](https://devblogs.microsoft.com/directx/gpus-in-the-task-manager/).
