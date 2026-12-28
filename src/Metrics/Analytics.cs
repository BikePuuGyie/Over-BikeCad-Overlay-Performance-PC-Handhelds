using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Runtime.InteropServices;

namespace OverBikeCad.Metrics;

internal static class Performance
{
    // Mean absolute deviation from median interval, normalized to the median.
    public static int? Score(double[] samples)
    {
        if (samples==null || samples.Length<24) return null;
        var sorted=(double[])samples.Clone();
        Array.Sort(sorted);
        double median=sorted[sorted.Length/2];
        if (median<=0) return null;
        return (int)Math.Clamp(Math.Round(100-100*sorted.Average(x=>Math.Abs(x-median))/median),0,100);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct PowerState
    {
        public byte Ac,Present,Charging,Discharging;
        public uint Spare,Capacity,Remaining;
        public int Rate;
        public uint Seconds,Alert1,Alert2;
    }
    [DllImport("powrprof.dll")]
    static extern uint CallNtPowerInformation(int level, IntPtr input, uint length, out PowerState state, uint output);
    public static double BatteryWatts()
    {
        try
        {
            if (CallNtPowerInformation(5,IntPtr.Zero,0,out var b,(uint)Marshal.SizeOf<PowerState>())==0 &&
                b.Discharging!=0 && b.Present!=0 && b.Ac==0 && Math.Abs((long)b.Rate) is >=500 and <=500000)
                return Math.Abs(b.Rate)/1000d;
        }
        catch (Exception) { }
        return 0;
    }
}

internal record Session(string Game,DateTime Start,double Seconds,double Fps,double Peak)
{
    public string When => Start.ToString("MMM dd  HH:mm");
    public string Duration => TimeSpan.FromSeconds(Seconds).ToString(@"hh\:mm\:ss");
    public string Average => Fps.ToString("0.0");
    public string Temperature => Peak>0 ? $"{Peak:0} °C" : "—";
}

internal sealed class PlayLog
{
    static string FileName => Path.Combine(Settings.Dir,"sessions.json");
    public List<Session> Past {get;} = new();
    string current;
    DateTime start;
    long last;
    double duration,weighted,peak;
    public PlayLog()
    {
        try { if(File.Exists(FileName)) Past.AddRange(JsonSerializer.Deserialize<List<Session>>(File.ReadAllText(FileName)).Take(300)); }
        catch(Exception ex) { App.Log(ex); }
    }
    public Session Live => duration>0 ? new(current,start,duration,weighted/duration,peak) : null;
    public void Tick(string game,double fps,double temperature,long now)
    {
        if(game==null || fps<=0)
        {
            if(now-last>15000) End();
            return;
        }
        if(current!=game || now-last>15000)
        {
            End(); current=game; start=DateTime.Now; last=now;
        }
        double delta=(now-last)/1000d;
        if(delta>0 && delta<2) { duration+=delta; weighted+=delta*fps; }
        peak=Math.Max(peak,temperature);
        last=now;
    }
    public void End()
    {
        if(duration>=3)
        {
            Past.Insert(0,Live);
            if(Past.Count>300) Past.RemoveAt(300);
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.WriteAllText(FileName+".tmp",JsonSerializer.Serialize(Past));
                File.Move(FileName+".tmp",FileName,true);
            }
            catch(Exception ex) {App.Log(ex);}
        }
        current=null; duration=weighted=peak=0;
    }
}

internal record Report(string Game,string Label,double Fps,double Low,double Ultra)
{
    public override string ToString()=>Label;
    public static Report Read(string path)
    {
        var lines=File.ReadLines(path).Take(10).ToArray();
        if(lines.Length<8 || !lines[0].StartsWith("OVER BIKECAD")) return null;
        int sep=lines[1].LastIndexOf(" (",StringComparison.Ordinal);
        if(sep<=0) return null;
        double Value(int i,string key)
        {
            if (!lines[i].StartsWith(key)) throw new FormatException();
            double v=double.Parse(lines[i].Substring(key.Length).Trim().Replace(',','.'),CultureInfo.InvariantCulture);
            return double.IsFinite(v) && v>=0 ? v : throw new FormatException();
        }
        string game=lines[1][..sep];
        return new(game,lines[2].Split(" local")[0]+"  ·  "+lines[1].Split(")  ").Last(),Value(5,"Average FPS"),Value(6,"1% low"),Value(7,"0.1% low"));
    }
    public static List<Report> Load()
    {
        var result=new List<Report>();
        try
        {
            if(Directory.Exists(Benchmark.Folder))
                foreach(var f in Directory.EnumerateFiles(Benchmark.Folder,"*.txt").OrderByDescending(x=>x).Take(500))
                {
                    try { if(Read(f) is Report r) result.Add(r); } catch(Exception) {}
                }
        }
        catch(Exception ex){App.Log(ex);}
        return result;
    }
}
