using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace XSlayer;

public sealed class StereoMeter : FrameworkElement
{
    private double left = -72, right = -72;
    private static readonly Brush Off = new SolidColorBrush(Color.FromRgb(53, 65, 55));
    private static readonly Brush On = new SolidColorBrush(Color.FromRgb(165, 241, 84));
    private static readonly Brush High = new SolidColorBrush(Color.FromRgb(230, 196, 88));
    public void Set(double l, double r)
    {
        if (left == l && right == r) return;
        left = l; right = r;
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        const int count = 27;
        double step = (ActualWidth - 17) / count;
        if (step < 2) return;
        for (int channel = 0; channel < 2; channel++)
        {
            double y = channel * 13;
            var label = new FormattedText(channel == 0 ? "L" : "R", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Consolas"), 10, Brushes.Silver, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label, new(0, y));
            double fraction = Math.Clamp(((channel == 0 ? left : right) + 72) / 72, 0, 1);
            for (int i = 0; i < count; i++)
                dc.DrawRoundedRectangle(i >= fraction * count ? Off : i >= 25 ? High : On,
                    null, new(15 + i * step, y + 3, step - 2, 6), 1, 1);
        }
    }
}

public sealed class GainPlot : FrameworkElement
{
    private double[] gains = new double[5];
    private static readonly Brush Line = new SolidColorBrush(Color.FromRgb(171, 235, 109));
    public void Set(double[] values) { gains = (double[])values.Clone(); InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth, height = ActualHeight;
        if (width < 12 || height < 8) return;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(19, 26, 21)), null, new(0,0,width,height), 6,6);
        var grid = new Pen(new SolidColorBrush(Color.FromRgb(50, 62, 52)), .7);
        double mid = height * .5;
        for (int i = 1; i <= 3; i++) dc.DrawLine(grid,new(5,height*i/4),new(width-5,height*i/4));
        var points = gains.Select((gain, i) => new Point(6 + i * (width-12)/4, mid - gain*(height-10)/24)).ToArray();
        foreach (var p in points) dc.DrawLine(grid, new(p.X,4), new(p.X,height-4));
        var shape = new StreamGeometry();
        using(var path = shape.Open())
        {
            path.BeginFigure(points[0], false, false);
            for (int i = 1; i < points.Length; i++)
            {
                double x = (points[i-1].X + points[i].X) / 2;
                path.BezierTo(new(x, points[i-1].Y), new(x, points[i].Y), points[i], true, false);
            }
        }
        dc.DrawGeometry(null, new Pen(Line, 1.8), shape);
        foreach (var p in points) dc.DrawEllipse(Line, null, p, 2.6, 2.6);
    }
}
