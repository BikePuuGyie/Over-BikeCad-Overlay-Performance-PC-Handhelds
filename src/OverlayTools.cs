using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using OverBikeCad.Metrics;
using Path = System.IO.Path;

namespace OverBikeCad;

public partial class MainWindow
{
    ToolStripMenuItem _half, _recordItem, _targetMenu;
    GameInfo _lastGame;
    FrameStats _lastStats;
    Benchmark _run;
    bool _foregroundGame;
    double ScaleFactor => _cfg.Size switch { 2 => .5, 1 => 1.5, _ => 1 };
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    void ShapeWindow()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = (int)Math.Ceiling(ActualWidth*dpi.DpiScaleX);
        int h = (int)Math.Ceiling(ActualHeight*dpi.DpiScaleY);
        int d = Math.Min(Math.Min(w,h), (int)(2*RootBorder.CornerRadius.TopLeft*dpi.DpiScaleX));
        var region = Native.CreateRoundRectRgn(0,0,w+1,h+1,d,d);
        if (region != IntPtr.Zero && Native.SetWindowRgn(new WindowInteropHelper(this).Handle,region,true)==0)
            DeleteObject(region);
        if (!_unlocked) ApplyPosition();
    }

    void Notice(string message) => _tray.ShowBalloonTip(3500,"Over BikeCad",message,ToolTipIcon.Info);

    bool IsGame(int pid)
    {
        if (pid <= 4 || pid == Environment.ProcessId || !_frames.IsPresenting(pid)) return false;
        try
        {
            using var proc = Process.GetProcessById(pid);
            return proc.ProcessName.ToLowerInvariant() is not
                ("explorer" or "dwm" or "searchhost" or "shellexperiencehost" or "startmenuexperiencehost"
                or "chrome" or "msedge" or "firefox" or "brave" or "opera" or "msedgewebview2"
                or "discord" or "steam" or "steamwebhelper" or "gamebar" or "applicationframehost"
                or "systemsettings" or "taskmgr" or "code" or "devenv" or "vlc" or "obs64"
                or "windowsterminal" or "textinputhost" or "armourycrate" or "rog live service");
        }
        catch { return false; }
    }

    void SyncVisibility(bool game)
    {
        bool show = _cfg.Visible && (!_cfg.AutoHide || game);
        if (show != IsVisible) { if (show) Show(); else Hide(); }
    }

    void AddTools(ContextMenuStrip menu)
    {
        _recordItem = new ToolStripMenuItem("Start benchmark   F7",null,(_,_) => ToggleRecording());
        menu.Items.Add(_recordItem);
        menu.Items.Add("Open benchmark reports",null,(_,_) =>
        {
            try
            {
                Directory.CreateDirectory(Benchmark.Folder);
                Process.Start(new ProcessStartInfo(Benchmark.Folder) {UseShellExecute=true});
            }
            catch(Exception ex) { Notice(ex.Message); }
        });
        var auto = new ToolStripMenuItem("Auto-hide on desktop") { Checked=_cfg.AutoHide, CheckOnClick=true };
        auto.Click += (_,_) => { _cfg.AutoHide=auto.Checked; _cfg.Save(); SyncVisibility(_foregroundGame); };
        menu.Items.Add(auto);
        _targetMenu = new ToolStripMenuItem();
        _showTarget = SetTarget;
        void SetTarget(int value)
        {
            _cfg.Target = value;
            _targetMenu.Text = "FPS target   " + (value==0 ? "Off" : value.ToString());
            foreach (ToolStripItem item in _targetMenu.DropDownItems)
                if (item is ToolStripMenuItem option) option.Checked = Equals(option.Tag,value);
        }
        foreach (int n in new[]{0,30,40,45,60,90,120,144,165,240})
            _targetMenu.DropDownItems.Add(n==0 ? "Off" : $"{n} FPS",null,(_,_) => { SetTarget(n); _cfg.Save(); }).Tag=n;
        var custom = new ToolStripTextBox { ToolTipText="1–1000 FPS, press Enter", MaxLength=4 };
        _targetMenu.DropDownItems.Add("Custom (1–1000) + Enter").Enabled=false;
        _targetMenu.DropDownItems.Add(custom);
        custom.KeyDown += (_,e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress=true;
            if (int.TryParse(custom.Text,out int v) && v is >=1 and <=1000)
            {
                SetTarget(v); _cfg.Save(); menu.Close();
            }
            else custom.SelectAll();
        };
        SetTarget(_cfg.Target);
        menu.Items.Add(_targetMenu);
        var clean = new ToolStripMenuItem("Clean DirectX shader cache + app RAM");
        clean.Click += async (_,_) =>
        {
            if (_run!=null) { Notice("Stop the benchmark before cleaning."); return; }
            clean.Enabled=false;
            try { Notice(await Task.Run(Clean)); }
            catch(Exception ex) { Notice(ex.Message); }
            finally { clean.Enabled=true; }
        };
        menu.Items.Add(clean);
        menu.Items.Add(new ToolStripSeparator());
    }

    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr handle);
    static string Clean()
    {
        string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"D3DSCache");
        int removed=0, skipped=0;
        long bytes=0;
        if (Directory.Exists(cache) && !File.GetAttributes(cache).HasFlag(FileAttributes.ReparsePoint))
        {
            var options = new EnumerationOptions { RecurseSubdirectories=true, AttributesToSkip=FileAttributes.ReparsePoint, IgnoreInaccessible=true };
            foreach(var file in new DirectoryInfo(cache).EnumerateFiles("*",options))
            {
                try
                {
                    long size=file.Length;
                    file.Delete();
                    removed++; bytes+=size;
                }
                catch(IOException) { skipped++; }
                catch(UnauthorizedAccessException) { skipped++; }
            }
        }
        GC.Collect();
        using var app=Process.GetCurrentProcess();
        bool trimmed=EmptyWorkingSet(app.Handle);
        return $"DirectX cache: {removed} files ({bytes/1048576d:F1} MB), {skipped} skipped. App RAM trim: {(trimmed ? "OK" : "unavailable")}.";
    }

    void ToggleRecording()
    {
        if (_run!=null) { FinishRecording(); return; }
        if (_lastGame==null || _lastStats==null || !IsGame(_lastGame.Pid))
        { Notice("Start a game and wait for FPS before pressing F7."); return; }
        _run = new Benchmark(_lastGame,_lastStats.Source);
        _frames.Presented += _run.Add;
        _recordItem.Text="Stop and export   F7";
        _recordItem.Checked=true;
    }
    void FinishRecording()
    {
        var run=_run;
        _frames.Presented -= run.Add;
        _run=null;
        _recordItem.Text="Start benchmark   F7";
        _recordItem.Checked=false;
        try { Notice(run.Export()); _dashboard?.ReloadReports(); }
        catch(Exception ex) { App.Log(ex); Notice("Export failed: "+ex.Message); }
    }

    void UpdateSession(FrameStats stats, GameInfo game)
    {
        _lastGame=game; _lastStats=stats;
        if (_run!=null && !_frames.IsPresenting(_run.Pid))
        {
            try { using var p=Process.GetProcessById(_run.Pid); if (p.HasExited) FinishRecording(); }
            catch (ArgumentException) { FinishRecording(); }
        }
        bool low=stats!=null && stats.Fps < _cfg.Target;
        TxtFps.Foreground=low ? CritB : Brushes.White;
        PillDot.Fill=low ? CritB : PinkB;
        TargetLabel.Foreground=low ? CritB : PinkB;
        TargetLabel.Text=_cfg.Target==0 ? "" : $"{(low ? "▼ BELOW" : "TARGET")} {_cfg.Target} FPS";
        SessionRow.Visibility=_run!=null || _cfg.Target!=0 ? Visibility.Visible : Visibility.Collapsed;
        PillRec.Visibility=_run!=null ? Visibility.Visible : Visibility.Collapsed;
        RecordingLabel.Text=_run==null ? "" : "● REC  "+(DateTime.Now-_run.Start).ToString(@"hh\:mm\:ss");
    }
}
