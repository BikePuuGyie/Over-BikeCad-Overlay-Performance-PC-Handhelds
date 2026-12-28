using System;
using System.Windows;
using OverBikeCad.Metrics;

namespace OverBikeCad;
public partial class MainWindow
{
    Action<int> _showTarget;
    Dashboard _dashboard;
    readonly PlayLog _history = new();
    string _profile="";
    void OpenDashboard()
    {
        if(_dashboard==null)
        {
            _dashboard=new Dashboard(_defaults,_profile,_history,RefreshSettings);
            _dashboard.Closed+=(_,_)=>_dashboard=null;
            _dashboard.Show();
        }
        _dashboard.WindowState=WindowState.Normal;
        _dashboard.Activate();
    }
    void RefreshSettings()
    {
        _showTarget(_cfg.Target);
        ApplyUiState();
    }
    void UpdateAnalytics(GameInfo g,FrameStats stats,SysSample sys)
    {
        string key=g!=null && g.ExeName!="?" ? g.ExeName : "";
        if (key!=_profile && (key=="" || _foregroundGame))
        {
            _profile=key;
            _cfg=key=="" ? _defaults : _defaults.ForGame(key);
            _cfg.Save();
            RefreshSettings();
            _dashboard?.AddGame(key);
        }
        int? score=Performance.Score(stats?.Graph);
        Pacing.Text=score.HasValue ? $"Frame pacing   {score}/100" : "Frame pacing   —";
        Pacing.Foreground=score>=90 ? GoodB : score>=75 ? WarnB : score.HasValue ? CritB : PinkB;
        double battery=sys.BatteryPct>=0 && !sys.IsCharging ? Performance.BatteryWatts() : 0;
        double watts=battery>0 ? battery : sys.TotalWatts;
        string efficiency=watts>0 && stats?.Fps>0 ? $"{(battery>0 ? "" : "≈")}{stats.Fps/watts:0.0} FPS/W" : "— FPS/W";
        Energy.Text=efficiency;
        CompactEnergy.Visibility=sys.BatteryPct>=0 ? Visibility.Visible : Visibility.Collapsed;
        CompactEnergy.Text=$"{TxtPowerSource.Text}   ·   {efficiency}";
        _history.Tick(_foregroundGame && key!="" ? key:null,stats?.Fps??0,sys.GpuTemp,Environment.TickCount64);
    }
}
