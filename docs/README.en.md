<p align="center"><img src="banner.png" width="100%" alt="PowerMenu Universal · Windows 11 x64"></p>
<p align="center">Power modes, cooling and lighting in one Windows menu.</p>
<p align="center"><img src="badges.svg" width="374" alt="v7.1 · Windows 11 x64 · GPL-3.0-only"></p>
<p align="center">
  <a href="https://github.com/mansorry-dev/PowerMenu-Universal/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/mansorry-dev/PowerMenu-Universal/total?label=Downloads&amp;labelColor=253542&amp;color=236f98"></a>
  <a href="https://github.com/mansorry-dev/PowerMenu-Universal/stargazers"><img alt="Stars" src="https://img.shields.io/github/stars/mansorry-dev/PowerMenu-Universal?label=Stars&amp;labelColor=253542&amp;color=966100&amp;style=flat"></a>
</p>
<p align="center"><a href="../ROADMAP.md#english">Roadmap</a>　·　<a href="#feedback">Feedback</a></p>

<p align="center">
  <a href="https://github.com/mansorry-dev/PowerMenu-Universal/releases/download/v7.1/PowerMenu-Universal-v7.1.zip"><img src="zip-en.svg" width="222" alt="Download portable ZIP"></a>
  &nbsp;
  <a href="https://github.com/mansorry-dev/PowerMenu-Universal/releases/download/v7.1/PowerMenu-Universal-v7.1-x64.msi"><img src="msi-en.svg" width="222" alt="Download MSI installer"></a>
</p>

<p align="center"><a href="../README.md">Русский</a>　·　<a href="README.txt">User guide</a>　·　<a href="https://github.com/mansorry-dev/PowerMenu-Universal/releases/download/v7.1/SHA256SUMS.txt">SHA-256</a>　·　<a href="https://github.com/mansorry-dev/PowerMenu-Universal/releases/download/v7.1/PowerMenu-Universal-v7.1-source.zip">Source</a>　·　<a href="../CHANGELOG.md">Changelog</a></p>

<p align="center">
  <img src="menu-alt-en.png" width="39%" alt="Main menu in dark mode">
  &nbsp;&nbsp;
  <img src="menu-en.png" width="39%" alt="Main menu in light mode">
</p>

<p align="center"><kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F10</kbd> open menu　·　<kbd>↑</kbd> <kbd>↓</kbd> select　·　<kbd>Enter</kbd> apply　·　<kbd>Esc</kbd> close</p>

## Get started

**Requires Windows 11 x64 and .NET Framework 4.8.** PowerMenu runs locally without an account, Codex or an API key. The binaries are unsigned. Download them from [Releases](https://github.com/mansorry-dev/PowerMenu-Universal/releases) and verify the SHA-256 checksums.

1. For the **portable ZIP**, extract the entire `PowerMenu` folder and run `PowerMenu.exe`. For the **MSI**, select **Install** and open PowerMenu Universal from Start. The installer targets your Windows account.
2. On the first screen, review supported features, choose a shortcut and optionally enable startup at sign-in. On the second screen, connect a controller or select **Finish**.
3. Open the menu over your current window. Click a mode or use the arrow keys and press **Enter**. A check mark identifies the active mode. **Esc** hides the menu and leaves PowerMenu in the system tray.

> Upgrading? Exit from the tray and back up `%LOCALAPPDATA%\PowerMenuRU`. Uninstall the earlier MSI before installing a newer one. Both editions share settings. Check the startup entry if you move the portable folder.

## Power modes

| Mode | Best for | Display off | Sleep |
| --- | --- | --- | --- |
| **Turbo** | Rendering, editing and compiling | 30 min | Never |
| **Normal** | Browsing, documents and everyday work | 10 min | 45 min |
| **Eco** | Leaving the PC on for background tasks | 1 min | Never |
| **Custom** | Your own CPU, GPU and device settings | Per profile | Per profile |

Change these defaults in **Settings → Timers** or edit a custom profile. Zero means never. Timers also apply on battery. Keeping a laptop awake can drain its battery faster.

## Customize your PC

- **Auto Eco** is off by default. When enabled, it switches to Eco after 30 idle minutes unless you set another interval. Activity restores your previous mode and profile. Manually selected Eco stays active.
- **Profiles** let you save separate settings for work and games. Use the Profile button below the modes, then choose a fan preset in Cooling.
- **Lighting** accepts HEX, RGB or a palette swatch. Try `#E0591E` for RGB 224, 89, 30. Select **Save**, then **Apply** to activate the entire custom profile. Use **Lights out** for temporary darkness without switching modes.
- **Monitor** compares uptime and estimated costs since startup or for the current day, week or month. Under **Estimate**, check the power estimate and enter your tariff in RUB per kWh.

<details>
<summary><strong>See settings, profiles and lighting</strong></summary>

<p>
  <img src="settings-en.png" width="53%" alt="Settings">
  <img src="profile-en.png" width="42%" alt="Profile editor">
</p>
<p>
  <img src="lighting-en.png" width="51%" alt="Fan, liquid cooler and GPU lighting">
  <img src="color-en.png" width="45%" alt="Color and brightness">
</p>

Screenshots use sample data. Available controls depend on your hardware.

</details>

## Compatibility

Power plans and timers work independently of optional controllers. Check **Settings → Hardware → Compatibility** on your PC.

| Feature | Compatibility | Requirements |
| --- | --- | --- |
| Power and timers | Tested on Windows 11 | Available Windows plans and settings. Some options depend on system policy or hardware |
| Sensors | Sensor dependent | Windows counters, NVIDIA NVML or sensors exposed by LibreHardwareMonitor or OpenHardwareMonitor |
| Shared RGB zone | Device dependent | Windows Dynamic Lighting and PowerMenu Lighting 1.3 for background control. Color and brightness support varies by device |
| GCC fan presets | Tested on this board | Supported GIGABYTE Control Center build on B850M EAGLE WIFI6E ICE and a separate helper. Presets can affect pump speed |
| Palit lighting | Tested on this model | ThunderMaster 4.17 with device 1569:F330 |
| Pump display | Brightness tested | ID-COOLING RLCD 1.5. The minimum brightness may leave a faint glow |
| Fan Control and OpenRGB | **Experimental** | Tested with simulated data. Physical hardware support has yet to be verified |

**[Report hardware compatibility](https://github.com/mansorry-dev/PowerMenu-Universal/issues/new?template=hardware-en.yml)** · Reports of working devices are welcome too. Reports are public.

<details>
<summary><strong>Connect Fan Control or OpenRGB</strong></summary>

Both integrations are off by default. Install the external utilities separately and use one controller per device.

- **[Fan Control](https://getfancontrol.com/docs/)**. Run one instance, assign three tested JSON profiles from `Configurations` and select a return profile. Running GCC blocks Fan Control commands. Verify RPM in Fan Control and confirm assignments again after updating the utility.
- **[OpenRGB](https://openrgb.org/sdk.html)**. Enable the local SDK server on `127.0.0.1:6742` with protocol 3 or higher. Switch one device to Direct mode and select it in PowerMenu to replace the shared zone. Auto restores the original colors unless another app changed them.
- Use **Restore control** while the controller is still available. If restoration fails, check the device manually in its own app.

</details>

> **Important.** Changing GCC presets restarts GCC. Changing Palit lighting restarts ThunderMaster. Save your changes first. Leave these integrations off if restarting could interfere with cooling or overclocking.

## Frequently asked questions

<details>
<summary><strong>Why is Auto Eco paused?</strong></summary>

Look below the active profile for the reason. PowerMenu checks input including XInput, Windows media sessions, listed games, BITS and file writes. Configure game processes and download folders under Advanced → Activity. File writes have a 60-second grace period before the idle countdown restarts. Music can also keep the PC active. Players without media sessions and downloads without visible file activity may go undetected.

</details>

<details>
<summary><strong>Does Eco close my apps?</strong></summary>

Automatic Eco never closes apps. Manual Eco can offer to close selected windows with confirmation. Add exceptions in Settings → Eco → Protected apps.

</details>

<details>
<summary><strong>How do I change the language, theme or shortcut?</strong></summary>

Use Language & theme to select English, Russian or the system language and a light, dark or system theme. Changes take effect immediately. Open Startup & keys to change shortcuts. If a key is busy, open the tray icon and choose a different key.

</details>

<details>
<summary><strong>How accurate are the cost estimates?</strong></summary>

The estimate uses the NVIDIA energy counter plus estimated power for other components, or an average whole-PC wattage you enter. External monitor consumption is excluded. Measure power at the wall for a more accurate input.

</details>

<details>
<summary><strong>How do I restart or uninstall PowerMenu?</strong></summary>

Close open dialogs and select Restart in the tray menu. PowerMenu restarts in the background. If a shutdown timer is active, you will be asked to confirm its cancellation.

Your power plan remains active after exit. Before uninstalling, restore the original plan under Advanced → Windows plan, disable automatic startup and return control to device utilities. Remove the GCC helper in Cooling. Exit PowerMenu from the tray. Delete the extracted portable folder or remove the MSI from Installed apps. Uninstall PowerMenu Lighting separately.

</details>

## Feedback

| What would you like to do? | What to include |
| --- | --- |
| [Report a bug](https://github.com/mansorry-dev/PowerMenu-Universal/issues/new?template=bug-en.yml) | Steps, expected behavior and actual result |
| [Suggest a feature](https://github.com/mansorry-dev/PowerMenu-Universal/issues/new?template=feature-en.yml) | The task and how you want PowerMenu to help |
| [Report hardware compatibility](https://github.com/mansorry-dev/PowerMenu-Universal/issues/new?template=hardware-en.yml) | Device model and test result |

Check [open issues](https://github.com/mansorry-dev/PowerMenu-Universal/issues) and the [roadmap](../ROADMAP.md#english). Omit personal data, full logs and settings files. Keep vulnerability details out of Issues. See the [security policy](../SECURITY.md).

## Development and license

[Build and test](BUILD.md) · [User guide](README.txt) · [Security and data](../SECURITY.md) · [Changelog](../CHANGELOG.md)

© 2026 **mansorry-dev**. Developed with assistance from OpenAI Codex. Licensed under the [GNU GPL version 3 only](../LICENSE) (`GPL-3.0-only`). See [component notes](../NOTICE.md).
