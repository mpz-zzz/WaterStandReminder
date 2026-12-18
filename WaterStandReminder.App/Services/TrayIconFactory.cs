using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace WaterStandReminder.App.Services;

internal static class TrayIconFactory
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon CreateWaterDropIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        // Rounded teal-blue badge background
        using (var bgBrush = new LinearGradientBrush(
            new Rectangle(1, 1, 30, 30),
            Color.FromArgb(255, 14, 165, 233),
            Color.FromArgb(255, 2, 132, 199),
            LinearGradientMode.ForwardDiagonal))
        {
            g.FillEllipse(bgBrush, 1, 1, 30, 30);
        }

        // Crisp white water droplet silhouette in center
        using var path = new GraphicsPath();
        path.AddBezier(
            new PointF(16f, 6.5f),
            new PointF(21.5f, 13.5f),
            new PointF(23f, 17.5f),
            new PointF(22.5f, 20.5f));
        path.AddArc(9.5f, 14f, 13f, 12f, 0f, 180f);
        path.AddBezier(
            new PointF(9.5f, 20.5f),
            new PointF(9f, 17.5f),
            new PointF(10.5f, 13.5f),
            new PointF(16f, 6.5f));
        path.CloseFigure();

        using (var dropBrush = new SolidBrush(Color.White))
        {
            g.FillPath(dropBrush, path);
        }

        // Subtle inner highlight
        using (var highlightPen = new Pen(Color.FromArgb(180, 186, 230, 253), 1.6f))
        {
            highlightPen.StartCap = LineCap.Round;
            highlightPen.EndCap = LineCap.Round;
            g.DrawArc(highlightPen, 12f, 16.5f, 6f, 6f, 110f, 75f);
        }

        var hIcon = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }
}
