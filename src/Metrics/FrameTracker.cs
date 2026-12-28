using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace OverBikeCad.Metrics
{
    public sealed class FrameStats
    {
        public double Fps, FrameTimeMs, Low1, Low01, LongestMs;
        public double[] Graph;
        public int Source;
        public bool CadenceFgLikely;
    }

    public sealed class FrameTracker : IDisposable
    {
        static readonly Guid DXGI = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        static readonly Guid D3D9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");
        static readonly Guid DXGKRNL = new Guid("802EC45A-1E99-4B83-9920-87C98277BA9D");
        const string SessionName = "OverBikeCad-PresentTrace";

        sealed class Stream { public readonly List<double> T = new List<double>(); public double Last; public int Adds; }

        readonly object _lock = new object();
        readonly Dictionary<(int pid, int src), Stream> _streams = new Dictionary<(int, int), Stream>();
        TraceEventSession _session;
        Thread _thread;

        public event Action<int,int,double> Presented;
        public string Error { get; private set; }

        static double Ms(DateTime t) => t.Ticks / 10000.0;
        static double NowMs => Ms(DateTime.Now);

        public void Start()
        {
            try
            {
                if (TraceEventSession.IsElevated() != true) { Error = "Run as administrator to read FPS"; return; }
                try { TraceEventSession.GetActiveSession(SessionName)?.Stop(true); } catch { }

                _session = new TraceEventSession(SessionName) { StopOnDispose = true, BufferSizeMB = 16 };
                // Optimized keywords to eliminate CPU overhead and prevent FPS drops
                _session.EnableProvider(DXGI, TraceEventLevel.Informational, 0x1UL);
                _session.EnableProvider(D3D9, TraceEventLevel.Informational, 0x1UL);
                _session.EnableProvider(DXGKRNL, TraceEventLevel.Informational, 0x1UL);
                _session.Source.AllEvents += OnEvent;

                _thread = new Thread(() =>
                {
                    try { _session.Source.Process(); }
                    catch (Exception ex) { Error = "Frame trace stopped: " + ex.Message; App.Log(ex); }
                }) { IsBackground = true, Name = "OverBikeCad ETW", Priority = ThreadPriority.BelowNormal };
                _thread.Start();
            }
            catch (Exception ex) { Error = "FPS unavailable: " + ex.Message; App.Log(ex); }
        }

        void OnEvent(TraceEvent e)
        {
            int id = (int)e.ID, src;
            Guid g = e.ProviderGuid;
            if (g == DXGI) { if (id != 42) return; src = 0; }
            else if (g == D3D9) { if (id != 1) return; src = 1; }
            else if (g == DXGKRNL) { if (id != 184) return; src = 2; }
            else return;

            double t = Ms(e.TimeStamp);
            int pid = e.ProcessID;
            Presented?.Invoke(pid, src, t);
            lock (_lock)
            {
                if (!_streams.TryGetValue((pid, src), out var s)) { s = new Stream(); _streams[(pid, src)] = s; }
                s.T.Add(t); s.Last = t;
                if (++s.Adds % 512 == 0)
                {
                    int cut = s.T.FindIndex(x => x >= t - 62000);
                    if (cut > 0) s.T.RemoveRange(0, cut);
                }
            }
        }

        public int SourceOf(int pid)
        {
            double now = NowMs;
            lock (_lock)
            {
                for (int src = 0; src < 3; src++)
                    if (_streams.TryGetValue((pid, src), out var s) && now - s.Last < 3000 && s.T.Count > 2) return src;
            }
            return -1;
        }

        public bool IsPresenting(int pid) => SourceOf(pid) >= 0;

        public int BusiestPid(int excludePid)
        {
            double now = NowMs; int best = -1, bestN = 0;
            lock (_lock)
            {
                foreach (var kv in _streams)
                {
                    var s = kv.Value;
                    if (kv.Key.pid == excludePid || kv.Key.pid <= 4 || now - s.Last > 3000) continue;
                    int n = 0;
                    for (int i = s.T.Count - 1; i >= 0 && s.T[i] > s.Last - 1000; i--) n++;
                    if (n > bestN) { bestN = n; best = kv.Key.pid; }
                }
                foreach (var k in _streams.Where(kv => now - kv.Value.Last > 15000).Select(kv => kv.Key).ToList()) _streams.Remove(k);
            }
            return bestN >= 10 ? best : -1;
        }

        public FrameStats GetStats(int pid)
        {
            int src = SourceOf(pid);
            if (src < 0) return null;
            double[] ts;
            lock (_lock) ts = _streams[(pid, src)].T.ToArray();
            if (ts.Length < 3) return null;

            double last = ts[^1];
            int i1 = ts.Length - 1;
            while (i1 > 0 && ts[i1 - 1] > last - 1000) i1--;
            int n = ts.Length - 1 - i1;
            double span = last - ts[i1];
            double fps = (n > 0 && span > 0) ? n * 1000.0 / span : 0;

            var ft = new List<double>(ts.Length);
            var ft30 = new List<double>(ts.Length);
            for (int i = 1; i < ts.Length; i++)
            {
                if (ts[i] < last - 60000) continue;
                double d = ts[i] - ts[i - 1];
                if (d <= 0 || d > 5000) continue;
                ft.Add(d);
                if (ts[i] >= last - 30000) ft30.Add(d);
            }
            if (ft.Count < 2) return null;

            // Detect alternating frame cadence (characteristic of active DLSS/FSR Frame Generation)
            bool altCadence = false;
            if (ft.Count >= 24)
            {
                int altHits = 0, checks = 0;
                for (int i = ft.Count - 20; i < ft.Count - 2; i++)
                {
                    double d0 = ft[i], d1 = ft[i + 1], d2 = ft[i + 2];
                    if ((d0 > d1 * 1.35 && d2 > d1 * 1.35) || (d1 > d0 * 1.35 && d1 > d2 * 1.35)) altHits++;
                    checks++;
                }
                altCadence = checks > 0 && (double)altHits / checks >= 0.45;
            }

            var sorted = ft30.Count > 0 ? ft30.OrderByDescending(x => x).ToArray() : ft.OrderByDescending(x => x).ToArray();
            double Low(double frac)
            {
                int k = Math.Max(1, (int)(sorted.Length * frac));
                double avg = 0; for (int i = 0; i < k; i++) avg += sorted[i];
                return 1000.0 / (avg / k);
            }

            return new FrameStats
            {
                Source = src,
                Fps = fps,
                FrameTimeMs = fps > 0 ? 1000.0 / fps : ft[^1],
                Low1 = Low(0.01),
                Low01 = Low(0.001),
                LongestMs = ft.Max(),
                Graph = ft.Skip(Math.Max(0, ft.Count - 150)).ToArray(),
                CadenceFgLikely = altCadence
            };
        }

        public void Dispose()
        {
            try { _session?.Dispose(); } catch { }
        }
    }
}
