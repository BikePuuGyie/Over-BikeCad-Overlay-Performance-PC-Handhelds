**Over BikeCad 1.4.2 for Windows x64** separates dedicated VRAM from shared GPU memory in both the full overlay and **F6** hardware graphs. This makes it easier to see how much system RAM an AMD APU is borrowing on handhelds such as the ROG Ally X.

![GPU memory breakdown with sample data](https://raw.githubusercontent.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/v1.4.2/docs/images/apu-memory.png)

### GPU memory fixes

- Read dedicated and shared usage independently from Windows counters on the selected GPU.
- Display game-specific dedicated and shared usage without substituting the entire adapter's usage when a process counter is missing.
- Scale dedicated memory bars correctly below 1 GB. Missing readings display **—**. Driver support and refresh timing can affect comparisons with Task Manager.

### Upgrading from V1.0.2?

- **F5** toggles full and compact modes. **F6** opens hardware graphs. **F11** cycles 0.5×, 1× and 1.5×.
- **F7** starts and stops a benchmark. Export frame intervals to CSV and a summary to TXT.
- **Tray → Performance Dashboard** lets you compare two runs, configure per-game profiles and review gaming history.
- See frame pacing, battery time and FPS/W. Set a silent FPS target or enable desktop auto-hide. The rose glass overlay now uses a clear, blur-free background.

### Download and install

Download **overbikecadv1-4-2.exe** under Assets. Exit any running copy from the tray, run Setup, and keep the existing folder. The installer includes the .NET runtime. The app requests administrator access for ETW tracing.

The installer is unsigned. Its SHA-256 is

```text
ddcf4873cc79f4c69eaca2702282c14131fabd1904b5d4b4cb7bc0a7dab1a11c
```

[Source, hotkeys and build instructions](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/tree/v1.4.2) · [MIT license](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/blob/v1.4.2/LICENSE) · [Report an issue](https://github.com/BikePuuGyie/Over-BikeCad-Overlay-Performance-PC-Handhelds/issues)
