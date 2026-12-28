using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OverBikeCad
{
    /// <summary>Filled frame-time graph with 16.7 / 33.3 ms guide lines.</summary>
    public class FrameGraph : FrameworkElement
    {
        const int Capacity = 150;
        double[] _data = Array.Empty<double>();

        static readonly Brush Bg = Frz(new SolidColorBrush(Color.FromArgb(0x1F, 255, 255, 255)));
        static readonly Brush Fill = Frz(new LinearGradientBrush(Color.FromArgb(0xC0, 0xFF, 0x6C, 0xB8), Color.FromArgb(0x30, 0xFF, 0x6C, 0xB8), 90));
        static readonly Pen Line = Frz(new Pen(new SolidColorBrush(Color.FromRgb(0xFF, 0xA6, 0xD6)), 1.4) { LineJoin = PenLineJoin.Round });
        static readonly Pen Guide = Frz(new Pen(new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)), 1) { DashStyle = DashStyles.Dash });
        static readonly Brush LabelB = Frz(new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255)));
        static readonly Typeface Tf = new Typeface(new FontFamily(new Uri("pack://application:,,,/"), "./Assets/Fonts/#Chakra Petch, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        static T Frz<T>(T f) where T : Freezable { f.Freeze(); return f; }

        public void SetData(double[] d) { _data = d ?? Array.Empty<double>(); InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0) return;
            dc.DrawRoundedRectangle(Bg, null, new Rect(0, 0, w, h), 6, 6);

            double max = 36;
            foreach (var v in _data) if (v > max) max = v;
            max = Math.Min(max * 1.1, 250);
            const double left = 22;
            double ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            foreach (var g in new[] { 16.7, 33.3 })
            {
                double y = h - g / max * h;
                dc.DrawLine(Guide, new Point(left, y), new Point(w - 2, y));
                var ft = new FormattedText(Math.Round(g).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                                           FlowDirection.LeftToRight, Tf, 9, LabelB, ppd);
                dc.DrawText(ft, new Point(4, y - ft.Height / 2));
            }

            int n = Math.Min(_data.Length, Capacity);
            if (n < 2) return;
            double step = (w - left - 2) / (Capacity - 1);
            double x0 = w - 2 - (n - 1) * step;
            int off = _data.Length - n;

            var area = new StreamGeometry();
            var line = new StreamGeometry();
            using (var a = area.Open())
            using (var l = line.Open())
            {
                a.BeginFigure(new Point(x0, h), true, true);
                for (int i = 0; i < n; i++)
                {
                    double v = Math.Min(_data[off + i], max);
                    var p = new Point(x0 + i * step, h - v / max * (h - 2));
                    a.LineTo(p, false, false);
                    if (i == 0) l.BeginFigure(p, false, false); else l.LineTo(p, true, true);
                }
                a.LineTo(new Point(w - 2, h), false, false);
            }
            area.Freeze(); line.Freeze();
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 6, 6));
            dc.DrawGeometry(Fill, null, area);
            dc.DrawGeometry(null, Line, line);
            dc.Pop();
        }
    }

    /// <summary>Rounded usage bar.</summary>
    public class MeterBar : FrameworkElement
    {
        static readonly Brush Track = new SolidColorBrush(Color.FromArgb(0x33, 255, 255, 255));
        double _value; Brush _brush = Brushes.White;

        static MeterBar() { Track.Freeze(); }

        public void Set(double v, Brush b)
        {
            if (double.IsNaN(v)) v = 0;
            _value = Math.Clamp(v, 0, 1); _brush = b; InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight, r = h / 2;
            if (w <= 0) return;
            dc.DrawRoundedRectangle(Track, null, new Rect(0, 0, w, h), r, r);
            if (_value > 0.002)
                dc.DrawRoundedRectangle(_brush, null, new Rect(0, 0, Math.Max(h, w * _value), h), r, r);
        }
    }
}
