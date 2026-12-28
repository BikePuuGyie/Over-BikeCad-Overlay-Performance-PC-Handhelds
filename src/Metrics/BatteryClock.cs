using System;
using System.Windows.Forms;

namespace OverBikeCad.Metrics;

internal static class BatteryClock
{
    static int initial = -1;
    static long since;
    public static string Label(SysSample sample)
    {
        int pct = sample.BatteryPct;
        if (pct < 0 || sample.IsCharging)
        {
            initial = -1;
            return pct < 0 ? "AC" : $"{pct}% AC";
        }
        long now = Environment.TickCount64;
        if (initial < pct) { initial = pct; since = now; }
        double seconds = SystemInformation.PowerStatus.BatteryLifeRemaining;
        if (seconds <= 0 && initial - pct >= 2 && now - since >= 60000)
            seconds = (now - since) / 1000d * pct / (initial - pct);
        if (seconds <= 0 || seconds > 359940) return $"{pct}%";
        int mins = Math.Max(1,(int)Math.Round(seconds/60));
        return $"{pct}%  ≈{mins/60}h {mins%60:00}m";
    }
}
