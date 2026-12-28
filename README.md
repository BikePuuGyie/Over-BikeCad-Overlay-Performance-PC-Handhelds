# Over BikeCad 1.4.2

A Windows performance overlay for desktop PCs and gaming handhelds such as the ROG Ally X. Monitor frame times, see how much RAM the GPU is using, and compare two runs of the same game without leaving your desktop.

[![Download Setup.exe for Windows x64](docs/images/setup.svg)](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/releases/download/v1.4.2/overbikecadv1-4-2.exe) [![Download source.zip](docs/images/source.svg)](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/releases/download/v1.4.2/source.zip)

[Release notes](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/releases/tag/v1.4.2) · [Hotkeys](#hotkeys) · [Build from source](#build-from-source)

![Illustrated preview of dedicated and shared memory in the full overlay and F6 view, using sample values](docs/images/apu-memory.png)

## Test in ROG Ally X (v1.4.1) Screenshot

<table>
<tr>
  <td align="center" width="33%"><a href="docs/images/ally-x-full.jpg"><img src="docs/images/ally-x-full.jpg" alt="Over BikeCad v1.4.1 on ROG Ally X in Full telemetry mode" width="100%"></a><br><strong>Full telemetry</strong></td>
  <td align="center" width="33%"><a href="docs/images/ally-x-compact.jpg"><img src="docs/images/ally-x-compact.jpg" alt="Over BikeCad v1.4.1 on ROG Ally X in Compact FPS (F5) mode" width="100%"></a><br><strong>Compact FPS (F5)</strong></td>
  <td align="center" width="33%"><a href="docs/images/ally-x-graphs.jpg"><img src="docs/images/ally-x-graphs.jpg" alt="Over BikeCad v1.4.1 on ROG Ally X in Hardware graphs (F6) mode" width="100%"></a><br><strong>Hardware graphs (F6)</strong></td>
</tr>
</table>

These photos show real gameplay from ROG Ally X tests. The handheld frame and background were recreated for the gallery. Click any image to view it at full size.

## What changed in 1.4.2

On an AMD APU, a small dedicated memory reading tells only part of the story. **Full mode and F6 now report dedicated and shared GPU memory separately.** The full overlay has a meter for each pool.

| Reading | What it means |
| --- | --- |
| Dedicated VRAM | Memory in use against the GPU's dedicated capacity, including system memory reserved for graphics. The bar now scales correctly below 1 GB. |
| Shared GPU Memory | System RAM currently used by the GPU against the sharing limit. The limit is not RAM already occupied. |
| Game • Dedicated / Shared | Two usage values for the detected game process. The second number is shared usage, not a limit. |
| Windows budget | The overlay process's local DXGI budget, separate from physical capacity. |

The app matches Windows GPU memory counters to the selected adapter and physical node 0. It uses DXGI for capacity, displays 1024-based GB, and shows **—** when a counter is unavailable. Missing game values no longer fall back to adapter-wide totals.

To check a reading on your handheld, open **Task Manager → Performance → GPU** and compare the same adapter in the same scene. Refresh timing, rounding and driver support can affect readings. On multi-GPU systems the overlay selects the hardware adapter with the most dedicated video memory, which may differ from the game's GPU.

## Install or upgrade

1. Use Windows 10 version 2004 or later, or Windows 11, on x64. Download **overbikecadv1-4-2.exe** from [Releases](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/releases).
2. If upgrading, right-click the tray icon and choose **Exit**. Run the installer and keep the detected folder. No separate .NET installation is needed.
3. Launch Over BikeCad and open a game. Administrator access is requested for ETW frame tracing. Borderless windowed mode is recommended. Use the tray menu if a game reserves a hotkey.

The installer is unsigned. Check its SHA-256 against the [release notes](docs/RELEASE-v1.4.2.md) before running it.

```powershell
Get-FileHash .\overbikecadv1-4-2.exe -Algorithm SHA256
```

## Hotkeys

| Shortcut | Action |
| --- | --- |
| **F5** | Switch between full telemetry and the compact rectangle. From graphs, return to full mode. |
| **F6** | Toggle CPU, GPU, RAM, power and storage graphs with System Health Advisor. Press again to return. |
| **F7** | Start recording after FPS appears. Press again to stop and export TXT and CSV. |
| **F11** or **Ctrl + Shift + F11** | Cycle 0.5×, 1× and 1.5×. Oversized layouts shrink to fit. |
| **F12** | Unlock dragging. Press again to lock the overlay. |
| **Ctrl + Shift + F12** | Cycle screen corners. |
| **Ctrl + Shift + F10** | Show or hide the overlay. |
| **Right-click the tray icon** | Open Performance Dashboard, configure the overlay, open reports or exit. |

## Compare two runs

Record the same scene twice with **F7**, changing one setting between runs. Open **Tray → Performance Dashboard**, select the game, then choose runs A and B. A higher average alongside lower 1% lows can mean faster rendering with more noticeable hitches.

![Dashboard illustration with example profiles, two benchmark runs, and gaming history](docs/images/dashboard.png)

*Both illustrations use sample data. They show how to read the interface and are not device benchmark results.*

<details>
<summary>Earlier in-game screenshots · v1.0.2</summary>

These archived screenshots show the previous layout, before the GPU memory split and rectangular compact mode.

| Full overlay | Compact (F5) | Hardware graphs (F6) |
| --- | --- | --- |
| ![Archived full overlay](https://raw.githubusercontent.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/main/assets/ss_ob2.JPG) | ![Archived compact mode](https://raw.githubusercontent.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/main/assets/ss_ob3.JPG) | ![Archived hardware graphs](https://raw.githubusercontent.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/main/assets/ss_ob1.JPG) |

</details>

## Other additions since 1.0.2

| Feature | How to use it |
| --- | --- |
| Game profiles | Save the target FPS, scale, mode and position for each executable. |
| Frame pacing | Read the 0–100 consistency score alongside FPS, the frame-time graph, 1% and 0.1% lows, and the longest recent frame. A steady low frame rate can still score well. |
| Handheld efficiency | Check battery time and FPS per watt. The app uses discharge power when available. An approximate value marked ≈ uses available CPU/GPU sensors, which may overlap on APUs. |
| Gaming history | Review up to 300 recent sessions with play time, average FPS and peak GPU temperature. |
| Visibility and targets | Enable desktop auto-hide or set a silent 1–1000 FPS alert. Set the target to 0 to disable it. |
| Clear rose glass | A blur-free overlay with Chakra Petch lettering, a rectangular compact mode and a smaller handheld scale. |
| Tray cleaner | Close games first. This clears accessible DirectX shader cache files and trims the overlay's own working set. Shaders may recompile on the next launch. |

**Graphics Pipeline** shows upscaler, frame generation, ray tracing, neural rendering and low-latency indicators. These are estimates based on loaded modules and frame cadence. Protected games may hide details. Generated FPS can be overestimated if generated frames are already counted. The color indicator reflects frame pacing, not measured input latency.

**Local files** — Reports go to `Documents\Over BikeCad\Benchmarks`. Settings and session history stay in `%APPDATA%\OverBikeCad`. Updates are manual.

## Build from source

Install the .NET 8 x64 SDK and NSIS 3.11 on Windows. From the repository root, run the following in PowerShell.

```powershell
.\build-nsis.ps1
```

The first build restores NuGet packages. The script publishes the self-contained app to `publish` and creates `dist\overbikecadv1-4-2.exe`. For an alternative Inno Setup 6.3+ build, use `.\build.ps1`. The downloadable installer uses NSIS.

The [WPF source](src/OverBikeCad.csproj) uses ETW, LibreHardwareMonitor, Windows performance counters and Vortice.DXGI. See [GPU counters](src/Metrics/GpuMemory.cs) and [sampling](src/Metrics/SystemMonitor.cs).

## Feedback and licensing

[Report an issue](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/issues) with the app version, Windows build, GPU, driver version and steps to reproduce. For memory reports, include the matching Task Manager view and hide personal information.

Over BikeCad is published by BikePuuGyie under the [MIT License](LICENSE). [Chakra Petch](src/Assets/Fonts/OFL.txt) and [third-party dependencies](THIRD-PARTY.md) retain their own licenses.
