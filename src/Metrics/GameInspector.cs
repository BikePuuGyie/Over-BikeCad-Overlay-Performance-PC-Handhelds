using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace OverBikeCad.Metrics
{
    public sealed class GameInfo
    {
        public int Pid;
        public string ExeName = "?";
        public int Width, Height;
        public string Api = "—";
        public string Upscaler = "None";
        public string FrameGen = "Off";
        public bool FrameGenCapable;
        public bool FrameGenActive;
        public string RayTracing = "Off";
        public bool RayTracingActive;
        public string Neural = "None";
        public string Latency = "—";
        public bool Protected;
        public double RamGB;
        public double BusiestThread = -1;
    }

    public sealed class GameInspector
    {
        int _modPid = -1; DateTime _modAt = DateTime.MinValue; bool _protected;
        readonly HashSet<string> _mods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int _thrPid = -1; DateTime _thrAt; Dictionary<int, TimeSpan> _thr = new Dictionary<int, TimeSpan>();

        public GameInfo Inspect(int pid, IntPtr hwnd, int presentSource, bool cadenceFgLikely)
        {
            var gi = new GameInfo { Pid = pid };
            Process p;
            try { p = Process.GetProcessById(pid); } catch { return null; }
            using (p)
            {
                try { gi.ExeName = p.ProcessName + ".exe"; } catch { }
                try { gi.RamGB = p.WorkingSet64 / 1073741824.0; } catch { }
                if (hwnd == IntPtr.Zero) try { hwnd = p.MainWindowHandle; } catch { }
                if (hwnd != IntPtr.Zero && Native.GetClientRect(hwnd, out var r))
                { gi.Width = r.Right - r.Left; gi.Height = r.Bottom - r.Top; }

                RefreshModules(p, pid);
                gi.Protected = _protected;
                gi.BusiestThread = Busiest(p, pid);
            }
            Classify(gi, presentSource, cadenceFgLikely);
            return gi;
        }

        void RefreshModules(Process p, int pid)
        {
            if (pid == _modPid && (DateTime.UtcNow - _modAt).TotalSeconds < 6) return;
            _modPid = pid; _modAt = DateTime.UtcNow; _mods.Clear(); _protected = false;
            try
            {
                foreach (ProcessModule m in p.Modules) { _mods.Add(m.ModuleName); m.Dispose(); }
            }
            catch { _protected = true; }
        }

        double Busiest(Process p, int pid)
        {
            var now = DateTime.UtcNow;
            double el = (now - _thrAt).TotalMilliseconds;
            bool have = _thrPid == pid && el > 200;
            var cur = new Dictionary<int, TimeSpan>();
            double max = -1;
            try
            {
                foreach (ProcessThread t in p.Threads)
                {
                    try
                    {
                        var tt = t.TotalProcessorTime;
                        cur[t.Id] = tt;
                        if (have && _thr.TryGetValue(t.Id, out var prev))
                            max = Math.Max(max, (tt - prev).TotalMilliseconds / el * 100);
                    }
                    catch { }
                    finally { t.Dispose(); }
                }
            }
            catch { return -1; }
            _thr = cur; _thrPid = pid; _thrAt = now;
            return max < 0 ? -1 : Math.Min(100, max);
        }

        void Classify(GameInfo g, int src, bool cadenceFgLikely)
        {
            bool Has(string n) => _mods.Contains(n);
            bool Pre(string s) => _mods.Any(m => m.StartsWith(s, StringComparison.OrdinalIgnoreCase));

            if (_protected)
            {
                g.Api = src == 1 ? "DX9" : "—";
                g.Upscaler = g.FrameGen = g.RayTracing = g.Neural = g.Latency = "Protected";
                return;
            }

            if (src == 1) g.Api = "DX9";
            else if (Has("vulkan-1.dll") && !Has("d3d12.dll")) g.Api = "Vulkan";
            else if (Has("d3d12.dll")) g.Api = "DX12";
            else if (Has("d3d11.dll")) g.Api = "DX11";
            else if (Has("opengl32.dll")) g.Api = "OpenGL";

            var up = new List<string>();
            if (Has("nvngx_dlss.dll")) up.Add("DLSS");
            if (Pre("ffx_fsr") || Pre("amd_fidelityfx")) up.Add("FSR");
            if (Has("libxess.dll") || Has("libxess_dx11.dll")) up.Add("XeSS");
            g.Upscaler = up.Count > 0 ? string.Join(" + ", up) : "None";

            // True Frame Gen check: requires FG DLL loaded AND active alternating cadence (or Streamline FG)
            var fg = new List<string>();
            if (Has("nvngx_dlssg.dll") || Has("sl.dlss_g.dll")) fg.Add("DLSS FG");
            if (Pre("amd_fidelityfx_framegeneration") || Pre("ffx_frameinterpolation") || Pre("ffx_fsr3")) fg.Add("FSR FG");
            if (Has("libxess_fg.dll")) fg.Add("XeSS FG");
            g.FrameGenCapable = fg.Count > 0;
            g.FrameGenActive = g.FrameGenCapable && cadenceFgLikely;
            g.FrameGen = g.FrameGenActive ? $"{string.Join(" + ", fg)} (2× ON)" : (g.FrameGenCapable ? "Ready (Off)" : "Off");

            // Ray tracing detection
            if (Has("nvngx_dlssd.dll") || Pre("nvrtx") || Pre("dxr"))
            {
                g.RayTracingActive = true;
                g.RayTracing = Has("nvngx_dlssd.dll") ? "ON (Ray Recon)" : "ON (DXR)";
            }
            else if (g.Api == "DX12" || g.Api == "Vulkan")
            {
                g.RayTracingActive = false;
                g.RayTracing = "Off / Ready";
            }
            else
            {
                g.RayTracingActive = false;
                g.RayTracing = "Off";
            }

            var nn = new List<string>();
            if (Has("nvngx_dlss.dll")) nn.Add("DLSS SR");
            if (Has("nvngx_dlssd.dll")) nn.Add("Ray Recon");
            if (g.FrameGenActive) nn.Add("Frame Gen");
            if (Has("libxess.dll")) nn.Add("XeSS");
            g.Neural = nn.Count > 0 ? string.Join(" · ", nn) : "None";

            var lat = new List<string>();
            if (Has("sl.reflex.dll") || Has("nvlowlatencyvk.dll") || Has("sl.pcl.dll")) lat.Add("Reflex");
            if (Pre("amd_antilag") || Pre("ffx_antilag")) lat.Add("Anti-Lag 2");
            if (Has("libxell.dll")) lat.Add("XeLL");
            g.Latency = lat.Count > 0 ? string.Join(" + ", lat) : "—";
        }
    }
}
