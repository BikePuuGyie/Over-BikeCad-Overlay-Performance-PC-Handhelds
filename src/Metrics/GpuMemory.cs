using System;
using System.Diagnostics;
using System.Linq;

namespace OverBikeCad.Metrics;

internal static class GpuMemory
{
    public const double GiB = 1073741824d;
    // DXGI reports two non-shared pools. Reserved system memory is distinct
    // from ordinary RAM borrowed dynamically by the graphics adapter.
    public static double DedicatedLimit(ulong video, ulong reserved) => (video+(double)reserved)/GiB;
    public static string Amount(double value) => !double.IsFinite(value) || value<0 ? "—" :
        value is >0 and <0.005 ? "<0.01" : value.ToString("0.00");
    public static string Pair(double used,double limit) => $"{Amount(used)} / {Amount(limit)} GB";
    public static double Fraction(double used,double limit) =>
        limit>0 && used>=0 ? Math.Clamp(used/limit,0,1) : 0;

    public static string Instance(string[] names,string luid,int? pid)
    {
        if (string.IsNullOrWhiteSpace(luid) || pid is <=0) return null;
        string prefix=(pid.HasValue ? $"pid_{pid.Value}_" : "") + luid;
        return names.FirstOrDefault(n=>n.Equals(prefix+"_phys_0",StringComparison.OrdinalIgnoreCase))
            ?? names.FirstOrDefault(n=>n.Equals(prefix,StringComparison.OrdinalIgnoreCase));
    }
}

// One counter pair per LUID and physical node. A missing sample is -1, never
// silently replaced with an adapter total, process budget or stale reading.
internal sealed class GpuCounters : IDisposable
{
    PerformanceCounter dedicated,shared;
    readonly string category;
    readonly bool process;
    string instance;
    int boundPid=-1;
    long nextScan;

    public GpuCounters(bool perProcess)
    {
        process=perProcess;
        category=process ? "GPU Process Memory" : "GPU Adapter Memory";
    }

    PerformanceCounter Open(string name)
    {
        try { return new PerformanceCounter(category,name,instance,true); }
        catch { return null; }
    }

    static double Read(ref PerformanceCounter counter)
    {
        if (counter==null) return -1;
        try
        {
            long raw=counter.NextSample().RawValue;
            if(raw>=0) return raw/GpuMemory.GiB;
        }
        catch {}
        counter.Dispose();
        counter=null;
        return -1;
    }

    public (double dedicatedGB,double sharedGB) Sample(string luid,int pid=0)
    {
        if (pid!=boundPid)
        {
            Dispose();
            boundPid=pid;
            nextScan=0;
        }
        if(luid==null || (process && pid<=0)) return (-1,-1);
        long now=Environment.TickCount64;
        if(now>=nextScan)
        {
            nextScan=now+6000;
            string found=null;
            try { found=GpuMemory.Instance(new PerformanceCounterCategory(category).GetInstanceNames(),luid,process?pid:null); }
            catch {}
            if(found!=instance) { Dispose(); instance=found; }
            if(instance!=null)
            {
                dedicated??=Open("Dedicated Usage");
                shared??=Open("Shared Usage");
            }
            else nextScan=now+2000;
        }
        return (Read(ref dedicated),Read(ref shared));
    }
    public void Dispose()
    {
        dedicated?.Dispose(); shared?.Dispose();
        dedicated=shared=null;
        instance=null;
    }
}
