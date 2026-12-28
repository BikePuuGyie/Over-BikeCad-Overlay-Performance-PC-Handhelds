using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using OverBikeCad.Metrics;

namespace OverBikeCad;
public partial class Dashboard : Window
{
    readonly Settings defaults;
    readonly PlayLog log;
    readonly Action changed;
    readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromSeconds(2)};
    List<Report> reports=new();
    readonly string[] corners={"TopLeft","TopRight","BottomLeft","BottomRight","Custom"};
    string Key=>Games.SelectedIndex<=0 ? "" : Games.SelectedItem.ToString();
    Settings Selected=>Key=="" ? defaults : defaults.ForGame(Key);
    internal Dashboard(Settings settings,string current,PlayLog history,Action apply)
    {
        defaults=settings; log=history; changed=apply;
        InitializeComponent();
        Width=Math.Min(Width,SystemParameters.WorkArea.Width);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height);
        Mode.ItemsSource=new[]{"Full","Compact","Hardware graphs"};
        Scale.ItemsSource=new[]{"0.5x","1x","1.5x"};
        Position.ItemsSource=new[]{"Top left","Top right","Bottom left","Bottom right","Custom (F12 drag)"};
        Games.Items.Add("Default profile");
        foreach(var game in defaults.Profiles.Keys.OrderBy(x=>x)) AddGame(game);
        Games.SelectedIndex=0;
        if(current!="") Games.SelectedItem=current;
        ReloadReports();
        ShowHistory();
        clock.Tick+=(_,_)=>ShowHistory();
        clock.Start();
        Closed+=(_,_)=>clock.Stop();
    }
    internal void AddGame(string game)
    {
        if(game!="" && !Games.Items.Contains(game)) Games.Items.Add(game);
    }
    void Choose(object sender,SelectionChangedEventArgs e)
    {
        var s=Selected;
        Target.Text=s.Target.ToString();
        Mode.SelectedIndex=s.Graph ? 2 : s.Compact ? 1 : 0;
        Scale.SelectedIndex=(s.Size+1)%3;
        Position.SelectedIndex=Math.Max(0,Array.IndexOf(corners,s.Corner));
        Status.Text=Key=="" ? "New games inherit these settings. Launch a game to create its profile." : "Applied automatically when this game is detected.";
        BindReports();
    }
    void Save(object sender,RoutedEventArgs e)
    {
        if(!int.TryParse(Target.Text,out int target) || target is <0 or >1000)
        {Status.Text="Enter a target from 0 to 1000.";return;}
        var s=Selected;
        s.Target=target;
        s.Compact=Mode.SelectedIndex==1;
        s.Graph=Mode.SelectedIndex==2;
        s.Size=(Scale.SelectedIndex+2)%3;
        s.Corner=corners[Position.SelectedIndex];
        s.Save();
        changed();
        Status.Text="Saved  •  "+Games.SelectedItem;
    }
    void ShowHistory()
    {
        var rows=log.Past.ToList();
        var live=log.Live;
        if(live!=null) rows.Insert(0,live);
        History.ItemsSource=rows;
        Summary.Text=rows.Count==0 ? "Play a game for at least 3 seconds to record a session." :
            $"{rows.Count} sessions   •   {TimeSpan.FromSeconds(rows.Sum(s=>s.Seconds)).TotalHours:0.00} h   •   All games";
    }
    void Refresh(object sender,RoutedEventArgs e)=>ReloadReports();
    internal async void ReloadReports()
    {
        reports=await Task.Run(Report.Load);
        foreach(var r in reports) AddGame(r.Game);
        BindReports();
    }
    void BindReports()
    {
        string name=Key=="" ? reports.FirstOrDefault()?.Game : Key;
        var runs=reports.Where(r=>r.Game==name).ToList();
        First.ItemsSource=runs;
        Second.ItemsSource=runs;
        First.SelectedIndex=runs.Count>1 ? 1 : runs.Count-1;
        Second.SelectedIndex=runs.Count>0 ? 0 : -1;
        Compare(null,null);
    }
    void Compare(object sender,SelectionChangedEventArgs e)
    {
        Bars.Children.Clear();
        if(First.SelectedItem is not Report a || Second.SelectedItem is not Report b || a==b || a.Game!=b.Game)
        {
            Bars.Children.Add(new TextBlock{Text="Choose two different F7 runs for the same game.\nPress F7 to record, then F7 again to save a run.",Margin=new Thickness(0,24,0,0),Foreground=Brushes.LightPink});
            return;
        }
        double max=Math.Max(1,Math.Max(a.Fps,b.Fps));
        var pink=new SolidColorBrush(Color.FromRgb(255,129,183));
        var green=new SolidColorBrush(Color.FromRgb(109,235,193));
        void Row(string label,double x,double y)
        {
            var row=new DockPanel{Height=41};
            row.Children.Add(new TextBlock{Text=label,Width=86,VerticalAlignment=VerticalAlignment.Center});
            var pair=new StackPanel();
            void Bar(double n,Brush color)
            {
                var line=new DockPanel{Height=18};
                var val=new TextBlock{Text=n.ToString("0.0"),Width=57,Foreground=color,TextAlignment=TextAlignment.Right,FontSize=12};
                DockPanel.SetDock(val,Dock.Right);
                line.Children.Add(val);
                line.Children.Add(new ProgressBar{Maximum=max,Value=n,Height=8,Foreground=color,Background=Brushes.Transparent,BorderThickness=new Thickness(0)});
                pair.Children.Add(line);
            }
            Bar(x,pink); Bar(y,green);
            row.Children.Add(pair); Bars.Children.Add(row);
        }
        Row("Avg FPS",a.Fps,b.Fps); Row("1% low",a.Low,b.Low); Row("0.1% low",a.Ultra,b.Ultra);
        Bars.Children.Add(new TextBlock{Text=$"{a.Game}    •    B vs A   {b.Fps-a.Fps:+0.0;-0.0;0.0} FPS",FontSize=12,Foreground=Brushes.LightPink,TextTrimming=TextTrimming.CharacterEllipsis});
    }
}
