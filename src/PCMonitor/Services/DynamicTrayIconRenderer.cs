using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using PCMonitor.Models;

namespace PCMonitor.Services;

/// <summary>
/// Renders large, edge-fitted numeric measurements into a Windows system tray HICON
/// by measuring tight vector glyph bounds and safely releasing native GDI handles.
/// </summary>
public sealed class DynamicTrayIconRenderer : IDisposable
{
    private const int IconSize = 32;
    private const float OuterMargin = 1.5f;
    private const float RowGap = 2.0f;
    private const float EmMeasureSize = 100f;
    private const float MaxAspectStretch = 2.2f;

    private Icon? _currentIcon;

    public Icon RenderEntries(IReadOnlyList<string> entries, Color textColor, Color backgroundColor)
    {
        ArgumentNullException.ThrowIfNull(entries);

        using var bitmap = RenderBitmap(entries, textColor, backgroundColor);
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

    /// <summary>
    /// Renders the backing 32x32 bitmap directly (also used by tests to inspect pixel coverage).
    /// </summary>
    public static Bitmap RenderBitmap(IReadOnlyList<string> entries, Color textColor, Color backgroundColor)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var bitmap = new Bitmap(IconSize, IconSize);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Transparent);

        DrawBackground(graphics, backgroundColor);
        DrawEntries(graphics, entries, textColor);
        return bitmap;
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
        using var path = CreateRoundedRectangle(new Rectangle(0, 0, IconSize, IconSize), 5);
        graphics.FillPath(bgBrush, path);
    }

    private static void DrawEntries(Graphics graphics, IReadOnlyList<string> entries, Color textColor)
    {
        IReadOnlyList<string> lines = entries.Count == 0 ? ["PC"] : entries;
        float availableWidth = IconSize - (OuterMargin * 2f);
        float totalAvailableHeight = IconSize - (OuterMargin * 2f);
        float totalGap = RowGap * (lines.Count - 1);
        float slotHeight = (totalAvailableHeight - totalGap) / lines.Count;

        using var family = new FontFamily("Segoe UI");
        using var textBrush = new SolidBrush(textColor);

        for (int index = 0; index < lines.Count; index++)
        {
            float slotTop = OuterMargin + (index * (slotHeight + RowGap));
            var slot = new RectangleF(OuterMargin, slotTop, availableWidth, slotHeight);
            DrawScaledGlyphLine(graphics, family, lines[index], slot, textBrush);
        }
    }

    private static void DrawScaledGlyphLine(
        Graphics graphics,
        FontFamily family,
        string text,
        RectangleF slot,
        Brush textBrush)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        using var path = new GraphicsPath();
        path.AddString(
            text,
            family,
            (int)FontStyle.Bold,
            EmMeasureSize,
            PointF.Empty,
            StringFormat.GenericTypographic);

        RectangleF bounds = path.GetBounds();
        if (bounds.Width <= 0f || bounds.Height <= 0f)
        {
            return;
        }

        float rawScaleX = slot.Width / bounds.Width;
        float rawScaleY = slot.Height / bounds.Height;
        float scaleX = Math.Min(rawScaleX, rawScaleY * MaxAspectStretch);
        float scaleY = Math.Min(rawScaleY, rawScaleX * MaxAspectStretch);

        float scaledWidth = bounds.Width * scaleX;
        float scaledHeight = bounds.Height * scaleY;
        float targetLeft = slot.Left + ((slot.Width - scaledWidth) / 2f);
        float targetTop = slot.Top + ((slot.Height - scaledHeight) / 2f);

        using var matrix = new Matrix();
        matrix.Translate(targetLeft, targetTop);
        matrix.Scale(scaleX, scaleY);
        matrix.Translate(-bounds.Left, -bounds.Top);
        path.Transform(matrix);

        graphics.FillPath(textBrush, path);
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
