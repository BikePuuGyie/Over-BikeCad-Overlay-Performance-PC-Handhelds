using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;

namespace OverBikeCad.Metrics;

internal sealed class Benchmark
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Over BikeCad", "Benchmarks");
    public readonly DateTime Start = DateTime.Now;
    public readonly int Pid;
    readonly int source;
    readonly string game;
    readonly List<double> frames = new();
    double previous;
    bool stopped;
    public Benchmark(GameInfo info, int stream)
    {
        Pid = info.Pid;
        source = stream;
        game = $"{info.ExeName} ({Pid})  {info.Api}  {info.Width}×{info.Height}";
    }

    public void Add(int pid, int src, double time)
    {
        if (pid != Pid || src != source || time < Start.Ticks/10000d) return;
        lock (frames)
        {
            if (stopped || time <= previous) return;
            if (previous > 0) frames.Add(time - previous);
            previous = time;
        }
    }

    public string Export()
    {
        lock (frames) stopped = true;
        if (frames.Count == 0) return "No frame intervals recorded.";
        Directory.CreateDirectory(Folder);
        string stem = Path.Combine(Folder, Start.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture));
        double[] sorted = frames.OrderByDescending(x => x).ToArray();
        double Low(double part) => 1000 / sorted.Take((int)Math.Ceiling(part * sorted.Length)).Average();
        using (var csv = new StreamWriter(stem + ".csv"))
        {
            csv.WriteLine("Interval,Elapsed_ms,Frame_ms,FPS");
            double elapsed = 0;
            for (int i=0; i<frames.Count; i++)
            {
                double d = frames[i];
                elapsed += d;
                csv.WriteLine(FormattableString.Invariant($"{i+1},{elapsed:F3},{d:F3},{1000/d:F2}"));
            }
        }
        File.WriteAllText(stem + ".txt", $"""
            OVER BIKECAD   /   BENCHMARK
            {game}
            {Start:yyyy-MM-dd HH:mm:ss} local   •   {frames.Sum()/1000:F2} s sampled
            {frames.Count} ETW present intervals (source {source})

            Average FPS     {1000/frames.Average():F2}
            1% low          {Low(.01):F2}
            0.1% low        {Low(.001):F2}
            Mean frame      {frames.Average():F2} ms
            Longest frame   {sorted[0]:F2} ms
            Over 50 ms      {frames.Count(x => x>50)}

            Lows use the mean duration of the slowest intervals, rounded up to a whole sample.
            Includes pauses between presents. No estimated generated frames.
            """);
        return $"Saved TXT + CSV • {1000/frames.Average():F1} FPS average";
    }
}
