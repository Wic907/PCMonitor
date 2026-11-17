using System.Drawing;
using PCMonitor.Models;
using SkiaSharp;

namespace PCMonitor.Services;

/// <summary>
/// Renders large, edge-fitted numeric measurements into a 64x64 PNG icon stream
/// using SkiaSharp for Linux system tray (StatusNotifierItem) display.
/// </summary>
public static class SkiaTrayIconRenderer
{
    private const int IconSize = 64;
    private const float OuterMargin = 3.0f;
    private const float RowGap = 4.0f;
    private const float EmMeasureSize = 100f;
    private const float MaxAspectStretch = 2.2f;

    public static byte[] RenderPngBytes(IReadOnlyList<string> entries, Color textColor, Color backgroundColor)
    {
        ArgumentNullException.ThrowIfNull(entries);

        using var bitmap = RenderBitmap(entries, textColor, backgroundColor);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public static SKBitmap RenderBitmap(IReadOnlyList<string> entries, Color textColor, Color backgroundColor)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var bitmap = new SKBitmap(IconSize, IconSize, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        DrawBackground(canvas, backgroundColor);
        DrawEntries(canvas, entries, textColor);
        canvas.Flush();

        return bitmap;
    }

    public static Color ResolveLevelColor(MetricLevel level) => level switch
    {
        MetricLevel.Hot => Color.FromArgb(220, 53, 69),
        MetricLevel.Warm => Color.FromArgb(217, 119, 6),
        MetricLevel.Normal => Color.FromArgb(16, 137, 62),
        _ => Color.FromArgb(71, 85, 105)
    };

    private static void DrawBackground(SKCanvas canvas, Color background)
    {
        if (background.A == 0)
        {
            return;
        }

        using var paint = new SKPaint
        {
            Color = ToSkColor(background),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };

        var rect = new SKRoundRect(new SKRect(0, 0, IconSize, IconSize), 10f, 10f);
        canvas.DrawRoundRect(rect, paint);
    }

    private static void DrawEntries(SKCanvas canvas, IReadOnlyList<string> entries, Color textColor)
    {
        IReadOnlyList<string> lines = entries.Count == 0 ? ["PC"] : entries;
        float availableWidth = IconSize - (OuterMargin * 2f);
        float totalAvailableHeight = IconSize - (OuterMargin * 2f);
        float totalGap = RowGap * (lines.Count - 1);
        float slotHeight = (totalAvailableHeight - totalGap) / lines.Count;

        using var typeface = SKTypeface.FromFamilyName(
            "DejaVu Sans",
            SKFontStyleWeight.Bold,
            SKFontStyleWidth.Normal,
            SKFontStyleSlant.Upright) ?? SKTypeface.Default;

        using var paint = new SKPaint
        {
            Color = ToSkColor(textColor),
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Typeface = typeface,
            TextSize = EmMeasureSize
        };

        for (int index = 0; index < lines.Count; index++)
        {
            float slotTop = OuterMargin + (index * (slotHeight + RowGap));
            var slot = new SKRect(OuterMargin, slotTop, OuterMargin + availableWidth, slotTop + slotHeight);
            DrawScaledGlyphLine(canvas, paint, lines[index], slot);
        }
    }

    private static void DrawScaledGlyphLine(SKCanvas canvas, SKPaint paint, string text, SKRect slot)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        using SKPath path = paint.GetTextPath(text, 0, 0);
        SKRect bounds = path.Bounds;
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

        var matrix = SKMatrix.CreateIdentity();
        matrix = SKMatrix.Concat(matrix, SKMatrix.CreateTranslation(targetLeft, targetTop));
        matrix = SKMatrix.Concat(matrix, SKMatrix.CreateScale(scaleX, scaleY));
        matrix = SKMatrix.Concat(matrix, SKMatrix.CreateTranslation(-bounds.Left, -bounds.Top));
        path.Transform(matrix);

        canvas.DrawPath(path, paint);
    }

    private static SKColor ToSkColor(Color color) =>
        new(color.R, color.G, color.B, color.A);
}
