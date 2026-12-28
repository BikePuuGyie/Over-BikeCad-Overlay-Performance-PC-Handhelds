using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using Vortice.DXGI;

namespace OverBikeCad.Metrics
{
    public sealed class SysSample
    {
        public double Gpu, Cpu;
        public double GpuTemp = -1, CpuTemp = -1;
        public double GpuWatts = -1, CpuWatts = -1, TotalWatts = -1;
        public int BatteryPct = -1;
        public bool IsCharging;
        public double VramUsedGB = -1, VramTotalGB = -1, VramBudgetGB = -1, GameVramGB = -1;
        public double SharedUsedGB = -1, SharedLimitGB = -1, GameSharedGB = -1;
        public double RamUsedGB, RamTotalGB;
        public string GpuName;
    }

    public sealed class SystemMonitor : IDisposable
    {
        const double GB = 1073741824.0;
        bool _init;
        PerformanceCounter _cpu;
        readonly Dictionary<string, PerformanceCounter> _engines = new Dictionary<string, PerformanceCounter>();
        readonly GpuCounters _adapterMem = new(false), _gameMem = new(true);
        DateTime _lastRefresh = DateTime.MinValue;
        string _luid, _gpuName;
        double _vramTotal = -1, _sharedLimit = -1;
        IDXGIAdapter3 _adapter;
        Computer _computer;

        void Init()
        {
            _init = true;
            try { _cpu = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total", true); _cpu.NextValue(); }
            catch { try { _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", true); _cpu.NextValue(); } catch { } }

            try
            {
                using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
                IDXGIAdapter1 best = null; ulong bestMem = 0;
                for (uint i = 0; factory.EnumAdapters1(i, out IDXGIAdapter1 a).Success; i++)
                {
                    var d = a.Description1;
                    ulong mem = (ulong)d.DedicatedVideoMemory;
                    if ((d.Flags & AdapterFlags.Software) == 0 && (best == null || mem > bestMem)) { best?.Dispose(); best = a; bestMem = mem; }
                    else a.Dispose();
                }
                if (best != null)
                {
                    var d = best.Description1;
                    _gpuName = d.Description;
                    _vramTotal = GpuMemory.DedicatedLimit(bestMem,(ulong)d.DedicatedSystemMemory);
                    _sharedLimit = (ulong)d.SharedSystemMemory / GB;
                    _luid = $"luid_0x{(uint)d.Luid.HighPart:X8}_0x{d.Luid.LowPart:X8}";
                    _adapter = best.QueryInterfaceOrNull<IDXGIAdapter3>();
                    best.Dispose();
                }
            }
            catch (Exception ex) { App.Log(ex); }

            // Initialize LibreHardwareMonitor for Temp & Wattage (CPU & GPU only to keep overhead near zero)
            try
            {
                _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
                _computer.Open();
            }
            catch (Exception ex) { App.Log(ex); }
        }

        bool OnAdapter(string instance) =>
            _luid == null || instance.IndexOf(_luid, StringComparison.OrdinalIgnoreCase) >= 0;

        void RefreshInstances()
        {
            _lastRefresh = DateTime.UtcNow;
            try
            {
                var names = new HashSet<string>(new PerformanceCounterCategory("GPU Engine").GetInstanceNames()
                    .Where(n => OnAdapter(n) && (n.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase) || n.Contains("engtype_Compute", StringComparison.OrdinalIgnoreCase))));
                foreach (var k in _engines.Keys.Where(k => !names.Contains(k)).ToList()) { _engines[k].Dispose(); _engines.Remove(k); }
                foreach (var n in names.Where(n => !_engines.ContainsKey(n)))
                {
                    try { var c = new PerformanceCounter("GPU Engine", "Utilization Percentage", n, true); c.NextValue(); _engines[n] = c; } catch { }
                }
            }
            catch { }
        }

        public SysSample Sample(int gamePid)
        {
            if (!_init) Init();
            if ((DateTime.UtcNow - _lastRefresh).TotalSeconds > 6) RefreshInstances();

            var s = new SysSample { GpuName = _gpuName, VramTotalGB = _vramTotal, SharedLimitGB = _sharedLimit };
            try { s.Cpu = Math.Min(100, _cpu?.NextValue() ?? 0); } catch { }

            var perType = new Dictionary<string, double>();
            foreach (var kv in _engines)
            {
                double v; try { v = kv.Value.NextValue(); } catch { continue; }
                int at = kv.Key.LastIndexOf("engtype_", StringComparison.OrdinalIgnoreCase);
                string type = at >= 0 ? kv.Key.Substring(at + 8) : "?";
                perType[type] = perType.TryGetValue(type, out var cur) ? cur + v : v;
            }
            s.Gpu = perType.Count > 0 ? Math.Min(100, perType.Values.Max()) : 0;

            // Read Temps & Wattage
            if (_computer != null)
            {
                try
                {
                    foreach (var hw in _computer.Hardware)
                    {
                        hw.Update();
                        if (hw.HardwareType == HardwareType.Cpu)
                        {
                            foreach (var sensor in hw.Sensors)
                            {
                                if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue &&
                                    (sensor.Name.Contains("Package") || sensor.Name.Contains("Tctl") || s.CpuTemp < 0))
                                    s.CpuTemp = sensor.Value.Value;
                                if (sensor.SensorType == SensorType.Power && sensor.Value.HasValue &&
                                    (sensor.Name.Contains("Package") || s.CpuWatts < 0))
                                    s.CpuWatts = sensor.Value.Value;
                            }
                        }
                        else if (hw.HardwareType == HardwareType.GpuNvidia || hw.HardwareType == HardwareType.GpuAmd || hw.HardwareType == HardwareType.GpuIntel)
                        {
                            foreach (var sensor in hw.Sensors)
                            {
                                if (sensor.SensorType == SensorType.Temperature && sensor.Value.HasValue &&
                                    (sensor.Name.Contains("Core") || s.GpuTemp < 0))
                                    s.GpuTemp = sensor.Value.Value;
                                if (sensor.SensorType == SensorType.Power && sensor.Value.HasValue &&
                                    (sensor.Name.Contains("Package") || sensor.Name.Contains("Board") || s.GpuWatts < 0))
                                    s.GpuWatts = sensor.Value.Value;
                            }
                        }
                    }
                    if (s.CpuWatts > 0 && s.GpuWatts > 0) s.TotalWatts = s.CpuWatts + s.GpuWatts;
                    else if (s.CpuWatts > 0) s.TotalWatts = s.CpuWatts;
                    else if (s.GpuWatts > 0) s.TotalWatts = s.GpuWatts;
                }
                catch { }
            }

            // Battery % for Handhelds / Laptops
            try
            {
                var pwr = System.Windows.Forms.SystemInformation.PowerStatus;
                if (!pwr.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery) && pwr.BatteryLifePercent is >= 0 and <= 1.0f)
                {
                    s.BatteryPct = (int)Math.Round(pwr.BatteryLifePercent * 100);
                    s.IsCharging = pwr.PowerLineStatus == PowerLineStatus.Online;
                }
            }
            catch { }

            (s.VramUsedGB,s.SharedUsedGB) = _adapterMem.Sample(_luid);
            (s.GameVramGB,s.GameSharedGB) = _gameMem.Sample(_luid,gamePid);

            try
            {
                if (_adapter != null)
                {
                    var info = _adapter.QueryVideoMemoryInfo(0, MemorySegmentGroup.Local);
                    s.VramBudgetGB = info.Budget / GB;
                }
            }
            catch { }

            var m = new Native.MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
            if (Native.GlobalMemoryStatusEx(ref m))
            {
                s.RamTotalGB = m.ullTotalPhys / GB;
                s.RamUsedGB = (m.ullTotalPhys - m.ullAvailPhys) / GB;
            }
            return s;
        }

        public void Dispose()
        {
            try { _computer?.Close(); } catch { }
            foreach (var c in _engines.Values) c.Dispose();
            _adapterMem.Dispose();
            _adapter?.Dispose();
            _gameMem?.Dispose();
            _cpu?.Dispose();
        }
    }
}
