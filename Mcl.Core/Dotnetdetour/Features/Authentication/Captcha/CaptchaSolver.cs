using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

namespace Mcl.Core.Dotnetdetour.Features.Authentication.Captcha;

/// <summary>
///     CPU-only 4399 captcha recognizer, a C# port of
///     https://github.com/guiwow1337/4399-captcha (<c>matcher.c</c>, MIT).
///     <para>
///         The captcha is a 60x30 JPEG with four overlapping colored glyphs. Each slot picks the
///         template whose ink pixels produce the fewest hits on background pixels ("violations"),
///         preferring the template with fewer ink pixels on a tie. Anchors may slide outside the
///         image; ink pixels that fall outside are ignored rather than counted as violations,
///         which is what makes edge-clipped glyphs recognizable.
///     </para>
/// </summary>
internal static class CaptchaSolver
{
    private const string LogModule = "Auth";

    /// <summary>Solves a JPEG image encoded as base64. Returns null when the image cannot be solved.</summary>
    public static string SolveBase64(string imageBase64)
    {
        if (string.IsNullOrWhiteSpace(imageBase64)) return null;

        byte[] jpeg;
        try
        {
            jpeg = Convert.FromBase64String(imageBase64);
        }
        catch (FormatException)
        {
            PluginLog.Debug(LogModule, "[4399] Captcha image is not valid base64");
            return null;
        }

        return Solve(jpeg);
    }

    /// <summary>Solves a JPEG image. Returns null when the image cannot be solved.</summary>
    public static string Solve(byte[] jpeg)
    {
        if (jpeg == null || jpeg.Length == 0) return null;

        var model = CaptchaModel.Instance;
        var ink = DecodeInk(jpeg, model);
        return ink == null ? null : Classify(ink, model);
    }

    /// <summary>Decodes the JPEG and thresholds it into the 1-bit ink map used by the matcher.</summary>
    private static bool[] DecodeInk(byte[] jpeg, CaptchaModel model)
    {
        using (var stream = new MemoryStream(jpeg, false))
        {
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0)
            {
                PluginLog.Debug(LogModule, "[4399] Captcha image has no frames");
                return null;
            }

            BitmapSource frame = decoder.Frames[0];
            if (frame.PixelWidth != model.ImageWidth || frame.PixelHeight != model.ImageHeight)
            {
                PluginLog.Debug(LogModule,
                    $"[4399] Captcha image is {frame.PixelWidth}x{frame.PixelHeight}, expected {model.ImageWidth}x{model.ImageHeight}");
                return null;
            }

            // Keep RGB (never grayscale) and let WIC convert the JPEG to packed BGR24 rows.
            BitmapSource rgb = frame.Format == PixelFormats.Bgr24
                ? frame
                : new FormatConvertedBitmap(frame, PixelFormats.Bgr24, null, 0.0);

            var stride = model.ImageWidth * 3;
            var pixels = new byte[stride * model.ImageHeight];
            rgb.CopyPixels(pixels, stride, 0);

            var ink = new bool[model.PixelCount];
            for (var i = 0; i < ink.Length; i++)
            {
                // Channel order does not matter for the sum, so this matches upstream's (R+G+B)/3.
                var luminance = (pixels[3 * i] + pixels[3 * i + 1] + pixels[3 * i + 2]) / 3;
                ink[i] = luminance < model.InkThreshold;
            }

            return ink;
        }
    }

    private static string Classify(bool[] ink, CaptchaModel model)
    {
        var characters = new char[model.SlotCount];
        for (var slot = 0; slot < model.SlotCount; slot++)
        {
            characters[slot] = ClassifySlot(ink, model, slot);
            if (characters[slot] == '?') return null;
        }

        return new string(characters);
    }

    private static char ClassifySlot(bool[] ink, CaptchaModel model, int slot)
    {
        var bestViolations = int.MaxValue;
        var bestInk = -1;
        var bestIndex = -1;

        for (var index = 0; index < model.Templates.Count; index++)
        {
            var template = model.Templates[index];
            var offsets = template.InkOffsets;
            var firstColumn = template.ColumnLow[slot];
            var lastColumn = template.ColumnHigh[slot];

            for (var anchorRow = 0; anchorRow < model.ImageHeight + model.PadY; anchorRow++)
            {
                var inkRow = anchorRow - model.PadY;
                for (var anchorColumn = firstColumn; anchorColumn <= lastColumn; anchorColumn++)
                {
                    var inkColumn = anchorColumn - model.PadX;
                    var violations = 0;
                    var overlap = 0;
                    var pixel = 0;

                    for (; pixel < template.InkCount; pixel++)
                    {
                        var y = inkRow + offsets[2 * pixel];
                        var x = inkColumn + offsets[2 * pixel + 1];
                        if ((uint)y >= (uint)model.ImageHeight || (uint)x >= (uint)model.ImageWidth)
                            continue; // Ink outside the image is neither overlap nor violation.

                        overlap++;
                        if (!ink[y * model.ImageWidth + x] && ++violations > bestViolations) break;
                    }

                    if (pixel < template.InkCount) continue; // Aborted early: this anchor cannot win.
                    if (overlap < template.MinOverlap) continue;

                    if (violations < bestViolations ||
                        (violations == bestViolations && template.InkCount < bestInk))
                    {
                        bestViolations = violations;
                        bestInk = template.InkCount;
                        bestIndex = index;
                    }
                }
            }
        }

        return bestIndex >= 0 ? model.Templates[bestIndex].Character : '?';
    }
}
