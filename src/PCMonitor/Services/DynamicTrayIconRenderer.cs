using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Renders live numeric temperature icons into an unmanaged HICON for the Windows system tray,
/// mirroring Core Temp's GDI dynamic icon approach while cleanly releasing native GDI handles.
/// </summary>
public sealed class DynamicTrayIconRenderer : IDisposable
{
    private const int IconSize = 32;
    private readonly Font _font = new("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
    private Icon? _currentIcon;

    public Icon RenderTemperatureIcon(double? temperatureC, MetricLevel level)
    {
        string text = temperatureC is null ? "--" : $"{Math.Clamp((int)Math.Round(temperatureC.Value), 0, 999)}°";
        Color background = GetBackgroundColor(level);

        using var bitmap = new Bitmap(IconSize, IconSize);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            graphics.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(background);
            using var path = CreateRoundedRectangle(new Rectangle(1, 1, IconSize - 2, IconSize - 2), 6);
            graphics.FillPath(bgBrush, path);

            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            using var textBrush = new SolidBrush(Color.White);
            graphics.DrawString(text, _font, textBrush, new RectangleF(0, 0, IconSize, IconSize), format);
        }

        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            // Clone into a managed Icon so we can destroy the raw HICON immediately and safely.
            using var transient = Icon.FromHandle(hIcon);
            var owned = (Icon)transient.Clone();
            ReplaceCurrentIcon(owned);
            return owned;
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        _currentIcon?.Dispose();
        _currentIcon = null;
        _font.Dispose();
    }

    private void ReplaceCurrentIcon(Icon nextIcon)
    {
        Icon? previous = _currentIcon;
        _currentIcon = nextIcon;
        previous?.Dispose();
    }

    private static Color GetBackgroundColor(MetricLevel level) => level switch
    {
        MetricLevel.Hot => Color.FromArgb(220, 53, 69),
        MetricLevel.Warm => Color.FromArgb(217, 119, 6),
        MetricLevel.Normal => Color.FromArgb(16, 137, 62),
        _ => Color.FromArgb(71, 85, 105)
    };

    private static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
