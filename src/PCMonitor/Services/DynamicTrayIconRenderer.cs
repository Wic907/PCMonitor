using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Renders compact numeric text entries into a Windows system tray HICON,
/// supporting custom foreground/background colors and safely releasing native GDI handles.
/// </summary>
public sealed class DynamicTrayIconRenderer : IDisposable
{
    private const int IconSize = 32;
    private const float MaxTextWidth = IconSize - 3f;
    private Icon? _currentIcon;

    public Icon RenderEntries(IReadOnlyList<string> entries, Color textColor, Color backgroundColor)
    {
        ArgumentNullException.ThrowIfNull(entries);

        using var bitmap = new Bitmap(IconSize, IconSize);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            graphics.Clear(Color.Transparent);

            DrawBackground(graphics, backgroundColor);
            DrawEntries(graphics, entries, textColor);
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

    public static Color ResolveLevelColor(MetricLevel level) => level switch
    {
        MetricLevel.Hot => Color.FromArgb(220, 53, 69),
        MetricLevel.Warm => Color.FromArgb(217, 119, 6),
        MetricLevel.Normal => Color.FromArgb(16, 137, 62),
        _ => Color.FromArgb(71, 85, 105)
    };

    public void Dispose()
    {
        _currentIcon?.Dispose();
        _currentIcon = null;
    }

    private static void DrawBackground(Graphics graphics, Color background)
    {
        if (background.A == 0)
        {
            return;
        }

        using var bgBrush = new SolidBrush(background);
        using var path = CreateRoundedRectangle(new Rectangle(1, 1, IconSize - 2, IconSize - 2), 6);
        graphics.FillPath(bgBrush, path);
    }

    private static void DrawEntries(Graphics graphics, IReadOnlyList<string> entries, Color textColor)
    {
        IReadOnlyList<string> lines = entries.Count == 0 ? ["PC"] : entries;
        float startSize = lines.Count == 1 ? 15f : 12.5f;
        float fittedSize = FitFontSize(graphics, lines, startSize);

        using var font = new Font("Segoe UI", fittedSize, FontStyle.Bold, GraphicsUnit.Pixel);
        using var textBrush = new SolidBrush(textColor);
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };

        float bandHeight = (float)IconSize / lines.Count;
        for (int index = 0; index < lines.Count; index++)
        {
            var slot = new RectangleF(0f, index * bandHeight, IconSize, bandHeight);
            graphics.DrawString(lines[index], font, textBrush, slot, format);
        }
    }

    private static float FitFontSize(Graphics graphics, IReadOnlyList<string> lines, float initialSize)
    {
        using var measureFormat = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.NoWrap
        };

        for (float size = initialSize; size >= 8.5f; size -= 0.5f)
        {
            using var probeFont = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel);
            bool fits = lines.All(line =>
                graphics.MeasureString(line, probeFont, int.MaxValue, measureFormat).Width <= MaxTextWidth);
            if (fits)
            {
                return size;
            }
        }

        return 8.5f;
    }

    private void ReplaceCurrentIcon(Icon nextIcon)
    {
        Icon? previous = _currentIcon;
        _currentIcon = nextIcon;
        previous?.Dispose();
    }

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
