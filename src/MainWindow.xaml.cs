using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using OverBikeCad.Metrics;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;

namespace OverBikeCad
{
    public partial class MainWindow : Window
    {
        const int HK_HIDE = 1, HK_SIZE = 2, HK_POS = 3, HK_DRAG = 4, HK_COMPACT = 5, HK_GRAPH = 6, HK_REC = 7, HK_F11 = 8;
        readonly Settings _defaults = Settings.Load();
        Settings _cfg;
        readonly FrameTracker _frames = new FrameTracker();
        readonly SystemMonitor _sys = new SystemMonitor();
        readonly GameInspector _game = new GameInspector();
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };

        NotifyIcon _tray;
        ToolStripMenuItem _miCompact, _miGraph, _miDrag, _miSize1, _miSize2;
        bool _isGraphMode = false;
        bool _unlocked = false;
        int _lockedGamePid = -1;

        readonly Queue<double> _cpuHist = new(), _gpuHist = new(), _ramHist = new(), _psuHist = new(), _ioHist = new();
        const int MaxPts = 45;
        PerformanceCounter _diskRead, _diskWrite;
        double _totalRamGb = 16.0;

        static readonly Brush GoodB = Frz(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x34, 0xD3, 0x99)));
        static readonly Brush WarnB = Frz(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFB, 0xBF, 0x24)));
        static readonly Brush CritB = Frz(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xF8, 0x71, 0x71)));
        static readonly Brush PinkB = Frz(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFF, 0x7E, 0xB8)));
        static T Frz<T>(T b) where T : Freezable { b.Freeze(); return b; }

        public MainWindow()
        {
            _cfg = _defaults;
            InitializeComponent();
            InitHardwareSpecs();
            SetupTray();
            _frames.Start();
            _timer.Tick += (_, _) => UpdateOverlay();
            _timer.Start();
        }

        bool _initialized;
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (_initialized) return;
            _initialized = true;
            IntPtr h = new WindowInteropHelper(this).Handle;
            SizeChanged += (_, _) => ShapeWindow();
            DpiChanged += (_, _) => Dispatcher.InvokeAsync(ShapeWindow);
            SetClickThrough(!_unlocked);

            HwndSource.FromHwnd(h)?.AddHook(WndProc);
            Native.RegisterHotKey(h, HK_HIDE, 0x0002 | 0x0004, 0x79); // Ctrl+Shift+F10
            Native.RegisterHotKey(h, HK_SIZE, 0x0002 | 0x0004, 0x7A); // Ctrl+Shift+F11
            Native.RegisterHotKey(h, HK_POS, 0x0002 | 0x0004, 0x7B);  // Ctrl+Shift+F12
            Native.RegisterHotKey(h, HK_DRAG, 0x0000, 0x7B);          // F12
            Native.RegisterHotKey(h, HK_COMPACT, 0x0000, 0x74);       // F5
            Native.RegisterHotKey(h, HK_GRAPH, 0x0000, 0x75);         // F6

            ApplyUiState();
            if (!Native.RegisterHotKey(h, HK_F11, 0x4000, 0x7A)) Notice("F11 is busy. Use Ctrl+Shift+F11 for size.");
            if (!Native.RegisterHotKey(h, HK_REC, 0x4000, 0x76))
                Notice("F7 is busy. Use Benchmark in the tray.");
            SyncVisibility(false);
        }

        void SetClickThrough(bool clickThrough)
        {
            IntPtr h = new WindowInteropHelper(this).Handle;
            long ex = (long)Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE);
            ex |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            if (clickThrough) ex |= Native.WS_EX_TRANSPARENT;
            else ex &= ~Native.WS_EX_TRANSPARENT;
            Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, (IntPtr)ex);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (_unlocked)
            {
                DragMove();
                _cfg.Corner = "Custom";
                _cfg.Left = Left;
                _cfg.Top = Top;
                _cfg.Save();
            }
        }

        void SetupTray()
        {
            System.Drawing.Icon appIcon = SystemIcons.Application;
            try
            {
                string icoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
                if (File.Exists(icoPath)) appIcon = new System.Drawing.Icon(icoPath);
                else appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;
            }
            catch { }

            _tray = new NotifyIcon { Icon = appIcon, Text = "Over BikeCad v1.4.2", Visible = true };
            var menu = new ContextMenuStrip();

            menu.Items.Add("Performance Dashboard…", null, (_, _) => OpenDashboard());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Show / hide   Ctrl+Shift+F10", null, (_, _) => ToggleVisible());
            _miCompact = new ToolStripMenuItem("Compact Mode (FPS + FG)   F5", null, (_, _) => ToggleCompact());
            _miGraph = new ToolStripMenuItem("Graph Mode (Hardware)   F6", null, (_, _) => ToggleGraph());
            menu.Items.Add(_miCompact);
            menu.Items.Add(_miGraph);
            AddTools(menu);

            var miSize = new ToolStripMenuItem("Size   F11 or Ctrl+Shift+F11");
            _miSize1 = new ToolStripMenuItem("1x (Normal)", null, (_, _) => { _cfg.Size = 0; _cfg.Save(); ApplyUiState(); });
            _miSize2 = new ToolStripMenuItem("1.5x (Large)", null, (_, _) => { _cfg.Size = 1; _cfg.Save(); ApplyUiState(); });
            miSize.DropDownItems.AddRange(new ToolStripItem[] { _half = new ToolStripMenuItem("0.5x (Handheld)", null, (_, _) => { _cfg.Size = 2; _cfg.Save(); ApplyUiState(); }), _miSize1, _miSize2 });
            menu.Items.Add(miSize);

            var miPos = new ToolStripMenuItem("Position   Ctrl+Shift+F12");
            foreach (var c in new[] { "TopLeft", "TopRight", "BottomLeft", "BottomRight" })
                miPos.DropDownItems.Add(c, null, (_, _) => { _cfg.Corner = c; _cfg.Save(); ApplyPosition(); });
            menu.Items.Add(miPos);

            _miDrag = new ToolStripMenuItem("Unlock to drag   F12", null, (_, _) => ToggleDrag());
            menu.Items.Add(_miDrag);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (_, _) => System.Windows.Application.Current.Shutdown());

            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (_, _) => ToggleVisible();
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0312)
            {
                switch (wParam.ToInt32())
                {
                    case HK_HIDE: ToggleVisible(); handled = true; break;
                    case HK_REC: ToggleRecording(); handled = true; break;
                    case HK_F11:
                    case HK_SIZE: _cfg.Size = (_cfg.Size + 1) % 3; _cfg.Save(); ApplyUiState(); handled = true; break;
                    case HK_POS: CycleCorner(); handled = true; break;
                    case HK_DRAG: ToggleDrag(); handled = true; break;
                    case HK_COMPACT: ToggleCompact(); handled = true; break;
                    case HK_GRAPH: ToggleGraph(); handled = true; break;
                }
            }
            return IntPtr.Zero;
        }

        void ToggleVisible() { _cfg.Visible = !_cfg.Visible; _cfg.Save(); SyncVisibility(_foregroundGame); }

        void ToggleCompact()
        {
            _cfg.Compact = !_isGraphMode && !_cfg.Compact;
            _isGraphMode = _cfg.Graph = false;
            _cfg.Save();
            ApplyUiState();
        }

        void ToggleGraph()
        {
            _isGraphMode = !_isGraphMode;
            _cfg.Graph = _isGraphMode;
            _cfg.Save();
            ApplyUiState();
        }

        void ToggleDrag()
        {
            _unlocked = !_unlocked;
            SetClickThrough(!_unlocked);
            RootBorder.BorderBrush = _unlocked ? WarnB : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x40, 0xFF, 0x98, 0xD6));
            _miDrag.Checked = _unlocked;
        }

        void CycleCorner()
        {
            string[] corners = { "TopLeft", "TopRight", "BottomLeft", "BottomRight" };
            int idx = Array.IndexOf(corners, _cfg.Corner);
            _cfg.Corner = corners[(idx + 1) % corners.Length];
            _cfg.Save();
            ApplyPosition();
        }

        void ApplyUiState()
        {
            _isGraphMode = _cfg.Graph;
            _miCompact.Checked = _cfg.Compact && !_isGraphMode;
            _miGraph.Checked = _isGraphMode;
            _miSize1.Checked = _cfg.Size == 0;
            _miSize2.Checked = _cfg.Size == 1;

            _half.Checked = _cfg.Size == 2;
            double scale = ScaleFactor;
            ScaleRoot.LayoutTransform = new ScaleTransform(scale, scale);

            if (_cfg.Compact && !_isGraphMode)
            {
                CompactPillPanel.Visibility = Visibility.Visible;
                ExpandedContainer.Visibility = Visibility.Collapsed;
                RootBorder.Padding = new Thickness(13*scale, 6*scale, 13*scale, 6*scale);
                RootBorder.CornerRadius = new CornerRadius(5*scale);
            }
            else
            {
                CompactPillPanel.Visibility = Visibility.Collapsed;
                ExpandedContainer.Visibility = Visibility.Visible;
                RootBorder.Padding = new Thickness(13*scale, 10*scale, 13*scale, 10*scale);
                RootBorder.CornerRadius = new CornerRadius(13*scale);

                FullOverlayPanel.Visibility = _isGraphMode ? Visibility.Collapsed : Visibility.Visible;
                GraphModePanel.Visibility = _isGraphMode ? Visibility.Visible : Visibility.Collapsed;
                ExpandedContainer.Width = _isGraphMode ? 385 : 340;
            }
            var work = SystemParameters.WorkArea;
            FitBox.MaxHeight = Math.Max(100,work.Height - 36 - RootBorder.Padding.Top*2);
            FitBox.MaxWidth = Math.Max(100,work.Width - 36 - RootBorder.Padding.Left*2);
            UpdateLayout();
            ShapeWindow();
            ApplyPosition();
        }

        void ApplyPosition()
        {
            var wa = SystemParameters.WorkArea;
            double m = 16;
            double w = ActualWidth > 0 ? ActualWidth : 368;
            double h = ActualHeight > 0 ? ActualHeight : 400;

            switch (_cfg.Corner)
            {
                case "TopRight": Left = wa.Right - w - m; Top = wa.Top + m; break;
                case "BottomLeft": Left = wa.Left + m; Top = wa.Bottom - h - m; break;
                case "BottomRight": Left = wa.Right - w - m; Top = wa.Bottom - h - m; break;
                case "Custom": Left = _cfg.Left; Top = _cfg.Top; break;
                default: Left = wa.Left + m; Top = wa.Top + m; break;
            }
        }

        void InitHardwareSpecs()
        {
            try
            {
                _diskRead = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
                _diskWrite = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");
                using (var s = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                    foreach (var item in s.Get())
                    {
                        string name = item["Name"]?.ToString()?.Replace("(R)", "").Replace("(TM)", "").Trim() ?? "CPU";
                        if (name.Length > 22) name = name.Substring(0, 22);
                        TxtCpuModel.Text = $"CPU • {name} ({item["NumberOfCores"]}C/{item["NumberOfLogicalProcessors"]}T)";
                        break;
                    }
                using (var s = new ManagementObjectSearcher("SELECT Capacity, Speed FROM Win32_PhysicalMemory"))
                {
                    long bytes = 0; uint speed = 0;
                    foreach (var item in s.Get()) { bytes += Convert.ToInt64(item["Capacity"]); speed = Convert.ToUInt32(item["Speed"]); }
                    if (bytes > 0) _totalRamGb = Math.Round(bytes / 1073741824.0, 0);
                    TxtRamSpec.Text = $"RAM • {_totalRamGb}GB {(speed >= 4800 ? "DDR5" : "DDR4")} {speed}MHz";
                }
                using (var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT MediaType, BusType FROM MSFT_PhysicalDisk"))
                    foreach (var item in s.Get())
                    {
                        int bus = Convert.ToInt32(item["BusType"]), media = Convert.ToInt32(item["MediaType"]);
                        TxtStorageSpec.Text = $"STORAGE • {(bus == 17 ? "NVMe M.2" : (media == 4 ? "SATA SSD" : "HDD"))} Active";
                        break;
                    }
            }
            catch { }
        }

        void UpdateOverlay()
        {
            int selfPid = Environment.ProcessId;
            IntPtr fgHwnd = Native.GetForegroundWindow();
            Native.GetWindowThreadProcessId(fgHwnd, out uint fgPidU);
            int fgPid = (int)fgPidU;

            int activePid = -1;
            _foregroundGame = fgPid != selfPid && IsGame(fgPid);
            if (_foregroundGame) activePid = fgPid;
            else if (IsGame(_lockedGamePid)) activePid = _lockedGamePid;
            else if (!_cfg.AutoHide)
            {
                int candidate = _frames.BusiestPid(selfPid);
                if (IsGame(candidate)) activePid = candidate;
            }
            if (activePid > 4) _lockedGamePid = activePid;
            SyncVisibility(_foregroundGame);

            var sys = _sys.Sample(activePid);
            var fStats = activePid > 4 ? _frames.GetStats(activePid) : null;
            var gInfo = activePid > 4 ? _game.Inspect(activePid, fgPid == activePid ? fgHwnd : IntPtr.Zero, fStats?.Source ?? -1, fStats?.CadenceFgLikely ?? false) : null;

            double watts = sys.TotalWatts > 0 ? Math.Round(sys.TotalWatts) : Math.Round(Math.Max(0, sys.CpuWatts) + Math.Max(0, sys.GpuWatts));
            TxtHeaderWatts.Text = $"{watts}W";
            TxtPowerSource.Text = BatteryClock.Label(sys);
            UpdateAnalytics(gInfo, fStats, sys);
            UpdateSession(fStats, gInfo);
            if (!string.IsNullOrEmpty(sys.GpuName))
            {
                TxtGpuFooter.Text = sys.GpuName;
                TxtGpuModel.Text = $"GPU • {sys.GpuName.Replace("NVIDIA GeForce ", "")}";
            }

            if (fStats != null && gInfo != null)
            {
                TxtGameExe.Text = gInfo.ExeName;
                TxtFps.Text = $"{Math.Round(fStats.Fps)}";
                TxtPillFps.Text = $"{Math.Round(fStats.Fps)}";
                TxtApi.Text = gInfo.Api;
                TxtRes.Text = gInfo.Width > 0 ? $"{gInfo.Width}×{gInfo.Height}" : "";
                TxtFrameTime.Text = $"{fStats.FrameTimeMs:0.0} ms";
                MainFrameGraph.SetData(fStats.Graph);
                TxtLow1.Text = $"{Math.Round(fStats.Low1)}";
                TxtLow01.Text = $"{Math.Round(fStats.Low01)}";
                TxtLongest.Text = $"{fStats.LongestMs:0.0} ms";

                if (gInfo.FrameGenActive && fStats.Fps > 0)
                {
                    string tech = gInfo.FrameGen.Split(' ')[0];
                    TxtPillFg.Text = $"(≈{fStats.Fps * 2:0} FPS 2× {tech})";
                    bool uneven = fStats.Graph.TakeLast(12).Any(ms => ms > Math.Max(50, 2.5*fStats.FrameTimeMs));
                    TxtPillFg.Foreground = fStats.FrameTimeMs > 34 || uneven ? CritB : GoodB;
                    TxtPillFg.Visibility = Visibility.Visible;
                }
                else TxtPillFg.Visibility = Visibility.Collapsed;

                // Bottleneck & Stutter Diagnostics (v1.0.1 မူလအတိုင်း)
                if (fStats.LongestMs >= 100)
                {
                    TxtBannerTitle.Text = "Stutters detected"; TxtBannerTitle.Foreground = WarnB;
                    TxtBannerDesc.Text = $"Longest frame {fStats.LongestMs:0.0} ms — shader compilation or asset streaming.";
                }
                else if (gInfo.BusiestThread >= 85 && sys.Gpu < 85)
                {
                    TxtBannerTitle.Text = "CPU is the limit"; TxtBannerTitle.Foreground = WarnB;
                    TxtBannerDesc.Text = $"Max thread {Math.Round(gInfo.BusiestThread)}% — lower crowd, traffic, or physics settings.";
                }
                else if (sys.Gpu >= 94)
                {
                    TxtBannerTitle.Text = "GPU is the limit"; TxtBannerTitle.Foreground = GoodB;
                    TxtBannerDesc.Text = "GPU fully utilized — enable or raise Upscaler (DLSS/FSR/XeSS) for higher FPS.";
                }
                else
                {
                    TxtBannerTitle.Text = "Optimal performance"; TxtBannerTitle.Foreground = GoodB;
                    TxtBannerDesc.Text = "Smooth frame pacing and balanced CPU/GPU utilization.";
                }

                // Graphics Pipeline
                TxtUpscaler.Text = gInfo.Upscaler;
                TxtFrameGen.Text = gInfo.FrameGen;
                TxtRayTracing.Text = gInfo.RayTracing;
                TxtNeural.Text = gInfo.Neural;
                TxtLatency.Text = gInfo.Latency;
            }
            else
            {
                TxtUpscaler.Text = TxtFrameGen.Text = TxtRayTracing.Text = TxtNeural.Text = TxtLatency.Text = "—";
                TxtGameExe.Text = _frames.Error ?? "Waiting for a game...";
                TxtFps.Text = "—"; TxtPillFps.Text = "0"; TxtPillFg.Visibility = Visibility.Collapsed;
                TxtFrameTime.Text = "—"; MainFrameGraph.SetData(Array.Empty<double>());
                TxtLow1.Text = TxtLow01.Text = TxtLongest.Text = "—";
                TxtBannerTitle.Text = "Waiting for a game"; TxtBannerTitle.Foreground = System.Windows.Media.Brushes.White;
                TxtBannerDesc.Text = "Open a game. Overlay follows foreground window.";
            }

            // Standard Overlay Bars
            double gpuT = sys.GpuTemp > 0 ? Math.Round(sys.GpuTemp) : 0;
            double gpuW = sys.GpuWatts > 0 ? Math.Round(sys.GpuWatts) : 0;
            TxtGpu.Text = $"{Math.Round(sys.Gpu)}% · {gpuT}°C · {gpuW}W";
            BarGpu.Set(sys.Gpu / 100.0, GetBarBrush(sys.Gpu, gpuT, 82, 85));

            double cpuT = sys.CpuTemp > 0 ? Math.Round(sys.CpuTemp) : 0;
            double cpuW = sys.CpuWatts > 0 ? Math.Round(sys.CpuWatts) : 0;
            TxtCpu.Text = $"{Math.Round(sys.Cpu)}% · {cpuT}°C · {cpuW}W";
            BarCpu.Set(sys.Cpu / 100.0, GetBarBrush(sys.Cpu, cpuT, 75, 88));

            double maxThr = gInfo != null && gInfo.BusiestThread >= 0 ? gInfo.BusiestThread : 0;
            TxtThread.Text = maxThr > 0 ? $"{Math.Round(maxThr)}%" : "—";
            BarThread.Set(maxThr / 100.0, GetBarBrush(maxThr, 0, 78, 90));

            double gameRam = gInfo != null ? gInfo.RamGB : 0;
            TxtGameRam.Text = gameRam > 0 ? $"{gameRam:0.0} GB" : "—";
            BarGameRam.Set(gameRam / Math.Max(1, sys.RamTotalGB), PinkB);

            TxtSysRam.Text = $"{sys.RamUsedGB:0.0} GB";
            BarSysRam.Set(sys.RamUsedGB / Math.Max(1, sys.RamTotalGB), PinkB);

            TxtVram.Text = GpuMemory.Pair(sys.VramUsedGB,sys.VramTotalGB);
            TxtShared.Text = GpuMemory.Pair(sys.SharedUsedGB,sys.SharedLimitGB);
            BarVram.Set(GpuMemory.Fraction(sys.VramUsedGB,sys.VramTotalGB), PinkB);
            BarShared.Set(GpuMemory.Fraction(sys.SharedUsedGB,sys.SharedLimitGB), PinkB);
            TxtVramGameVal.Text = GpuMemory.Pair(sys.GameVramGB,sys.GameSharedGB);
            GraphDedicated.Text = "Dedicated VRAM   " + TxtVram.Text;
            GraphShared.Text = "Shared   " + TxtShared.Text;
            TxtVramBudget.Text = sys.VramBudgetGB > 0 ? $"{sys.VramBudgetGB:0.0} GB" : "—";
            // ================================================
            // F6 HARDWARE & LANDSCAPE GRAPH ENGINE UPDATE
            // ================================================
            double ramTotal = sys.RamTotalGB > 0 ? Math.Round(sys.RamTotalGB, 0) : _totalRamGb;
            double ramPct = (sys.RamUsedGB / Math.Max(1, ramTotal)) * 100.0;
            double readMb = _diskRead != null ? Math.Round(_diskRead.NextValue() / 1048576.0, 1) : 0.0;
            double writeMb = _diskWrite != null ? Math.Round(_diskWrite.NextValue() / 1048576.0, 1) : 0.0;

            TxtCpuGraphLive.Text = $"{Math.Round(sys.Cpu)}% • {cpuT}°C • {cpuW}W";
            TxtCpuGraphLive.Foreground = GetBarBrush(sys.Cpu, cpuT, 75, 88);
            LineCpuGraph.Stroke = TxtCpuGraphLive.Foreground;

            TxtGpuGraphLive.Text = $"{Math.Round(sys.Gpu)}% • {gpuT}°C";
            TxtGpuGraphLive.Foreground = GetBarBrush(sys.Gpu, gpuT, 82, 85);
            LineGpuGraph.Stroke = TxtGpuGraphLive.Foreground;

            TxtRamGraphLive.Text = $"{sys.RamUsedGB:0.0} / {ramTotal:0} GB ({ramPct:0}%)";
            TxtRamGraphLive.Foreground = GetBarBrush(ramPct, 0, 75, 90);
            LineRamGraph.Stroke = TxtRamGraphLive.Foreground;

            TxtPsuGraphLive.Text = $"{watts}W (CPU {cpuW}W + GPU {gpuW}W)";
            TxtPsuGraphLive.Foreground = GetBarBrush(watts / 5.0, 0, 65, 85);
            LinePsuGraph.Stroke = TxtPsuGraphLive.Foreground;

            TxtStorageGraphLive.Text = $"R: {readMb:0.0} MB/s • W: {writeMb:0.0} MB/s";
            TxtStorageGraphLive.Foreground = TxtStorageSpec.Text.Contains("HDD") ? WarnB : GoodB;
            LineStorageGraph.Stroke = TxtStorageGraphLive.Foreground;

            DrawGraph(_cpuHist, sys.Cpu, CanvasCpuGraph, LineCpuGraph);
            DrawGraph(_gpuHist, sys.Gpu, CanvasGpuGraph, LineGpuGraph);
            DrawGraph(_ramHist, ramPct, CanvasRamGraph, LineRamGraph);
            DrawGraph(_psuHist, Math.Min(100, watts / 4.5), CanvasPsuGraph, LinePsuGraph);
            DrawGraph(_ioHist, Math.Min(100, (readMb + writeMb) / 4.0), CanvasStorageGraph, LineStorageGraph);

            // Smart Hardware Maintenance & Upgrade Advisor
            if (gpuT >= 85 || cpuT >= 90)
            {
                TxtHealthHeader.Text = "CRITICAL THERMAL ALERT"; TxtHealthHeader.Foreground = CritB;
                TxtHealthAdvice.Text = $"High temp ({gpuT}°C GPU / {cpuT}°C CPU). Clean dust filters or replace thermal paste.";
            }
            else if (TxtStorageSpec.Text.Contains("HDD"))
            {
                TxtHealthHeader.Text = "STORAGE BOTTLENECK"; TxtHealthHeader.Foreground = WarnB;
                TxtHealthAdvice.Text = "Game running on HDD. Move game to NVMe M.2/SSD to stop asset streaming stutters.";
            }
            else if (ramPct >= 88)
            {
                TxtHealthHeader.Text = "MEMORY PRESSURE WARNING"; TxtHealthHeader.Foreground = WarnB;
                TxtHealthAdvice.Text = $"RAM usage at {ramPct:0}%. Close background apps or upgrade RAM capacity.";
            }
            else if (maxThr >= 90)
            {
                TxtHealthHeader.Text = "CPU SINGLE-THREAD LIMIT"; TxtHealthHeader.Foreground = WarnB;
                TxtHealthAdvice.Text = $"Max core thread at {Math.Round(maxThr)}%. Lower crowd, traffic, or physics settings.";
            }
            else
            {
                TxtHealthHeader.Text = "SYSTEM HEALTH: OPTIMAL"; TxtHealthHeader.Foreground = GoodB;
                TxtHealthAdvice.Text = "Thermals, NVMe I/O speeds, power delivery, and graphics drivers are running cleanly.";
            }
        }

        Brush GetBarBrush(double load, double temp, double warn, double crit)
        {
            if (temp >= crit || load >= 92) return CritB;
            if (temp >= warn || load >= 78) return WarnB;
            return PinkB;
        }

        void DrawGraph(Queue<double> q, double val, Canvas c, Polyline line)
        {
            if (q.Count >= MaxPts) q.Dequeue();
            q.Enqueue(Math.Clamp(val, 0, 100));
            double w = c.ActualWidth > 0 ? c.ActualWidth : 365;
            double h = c.ActualHeight > 0 ? c.ActualHeight : 26;
            var pts = new PointCollection();
            int i = 0; double step = w / (MaxPts - 1);
            foreach (double v in q) { pts.Add(new Point(i * step, h - (v / 100.0 * (h - 4)) - 2)); i++; }
            line.Points = pts;
        }

        protected override void OnClosed(EventArgs e)
        {
            IntPtr h = new WindowInteropHelper(this).Handle;
            Native.UnregisterHotKey(h, HK_HIDE); Native.UnregisterHotKey(h, HK_SIZE);
            Native.UnregisterHotKey(h, HK_POS); Native.UnregisterHotKey(h, HK_DRAG);
            Native.UnregisterHotKey(h, HK_COMPACT); Native.UnregisterHotKey(h, HK_GRAPH);
            _timer.Stop();
            _history.End();
            _dashboard?.Close();
            Native.UnregisterHotKey(h, HK_REC); Native.UnregisterHotKey(h, HK_F11);
            if (_run != null) FinishRecording();
            _tray?.Dispose();
            _frames.Dispose();
            _sys.Dispose();
            base.OnClosed(e);
        }
    }
}
