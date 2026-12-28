using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace CertAdmin;

public sealed class ValidityRing : Control
{
    public static readonly StyledProperty<int[]> DistributionProperty =
        AvaloniaProperty.Register<ValidityRing, int[]>(nameof(Distribution), []);
    public int[] Distribution
    {
        get => GetValue(DistributionProperty);
        set => SetValue(DistributionProperty, value);
    }
    static ValidityRing() => AffectsRender<ValidityRing>(DistributionProperty);

    public override void Render(DrawingContext context)
    {
        var counts = Distribution;
        var total = counts.Sum();
        if (total == 0) return;
        string[] colors = ["#15B892", "#F4A530", "#F16378"];
        var center = Bounds.Size.Width / 2;
        var radius = center - 5;
        Point At(double a) => new(center + radius * Math.Sin(a), center - radius * Math.Cos(a));
        double start = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            var angle = Math.Tau * counts[i] / total;
            if (angle == 0) continue;
            var gap = Math.Min(.035, angle / 8);
            var arc = new StreamGeometry();
            using (var path = arc.Open())
            {
                path.BeginFigure(At(start + gap), false);
                path.ArcTo(At(start + angle - gap), new Size(radius, radius), 0,
                    angle - 2 * gap > Math.PI, SweepDirection.Clockwise);
                path.EndFigure(false);
            }
            context.DrawGeometry(null, new Pen(Brush.Parse(colors[i]), 9), arc);
            start += angle;
        }
    }
}
