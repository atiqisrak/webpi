using ImageMagick;

namespace WebPi.Core.Conversion;

/// <summary>Applies <see cref="EditOptions"/> to one frame: rotate/flip, crop, resize, color, then watermark.</summary>
internal static class ImageEdits
{
    public static void Apply(IMagickImage<float> image, EditOptions edits, List<string> warnings)
    {
        if (!edits.HasAny)
        {
            return;
        }

        RotateAndFlip(image, edits);
        Crop(image, edits);
        Resize(image, edits);
        Color(image, edits);
        Watermark(image, edits, warnings);
    }

    private static void RotateAndFlip(IMagickImage<float> image, EditOptions edits)
    {
        var degrees = ((edits.RotateDegrees % 360) + 360) % 360;
        if (degrees != 0)
        {
            image.Rotate(degrees);
            image.ResetPage();
        }

        if (edits.FlipHorizontal)
        {
            image.Flop();
        }

        if (edits.FlipVertical)
        {
            image.Flip();
        }
    }

    private static void Crop(IMagickImage<float> image, EditOptions edits)
    {
        if (!edits.HasCrop)
        {
            return;
        }

        var target = edits.CropAspectWidth / edits.CropAspectHeight;
        var current = (double)image.Width / image.Height;
        uint width = image.Width, height = image.Height;

        if (current > target)
        {
            width = (uint)Math.Max(1, Math.Round(image.Height * target));
        }
        else if (current < target)
        {
            height = (uint)Math.Max(1, Math.Round(image.Width / target));
        }

        if (width == image.Width && height == image.Height)
        {
            return;
        }

        var x = (int)((image.Width - width) / 2);
        var y = (int)((image.Height - height) / 2);
        image.Crop(new MagickGeometry(x, y, width, height));
        image.ResetPage();
    }

    private static void Resize(IMagickImage<float> image, EditOptions edits)
    {
        if (edits.Resize == ResizeMode.None)
        {
            return;
        }

        double w = image.Width, h = image.Height;
        double newW, newH;

        switch (edits.Resize)
        {
            case ResizeMode.Percent:
                var scale = Math.Clamp(edits.ResizePercent, 1, 1000) / 100;
                newW = w * scale;
                newH = h * scale;
                break;

            case ResizeMode.Width when edits.ResizeWidth > 0:
                newW = edits.ResizeWidth;
                newH = h * newW / w;
                break;

            case ResizeMode.Height when edits.ResizeHeight > 0:
                newH = edits.ResizeHeight;
                newW = w * newH / h;
                break;

            case ResizeMode.Fit when edits.ResizeWidth > 0 || edits.ResizeHeight > 0:
                var fx = edits.ResizeWidth > 0 ? edits.ResizeWidth / w : double.MaxValue;
                var fy = edits.ResizeHeight > 0 ? edits.ResizeHeight / h : double.MaxValue;
                var f = Math.Min(fx, fy);
                newW = w * f;
                newH = h * f;
                break;

            case ResizeMode.Exact when edits.ResizeWidth > 0 && edits.ResizeHeight > 0:
                newW = edits.ResizeWidth;
                newH = edits.ResizeHeight;
                break;

            default:
                return; // a size was not filled in
        }

        // "Only shrink" applies to proportional modes; Exact does what it says.
        if (edits.OnlyShrink && edits.Resize != ResizeMode.Exact && newW >= w && newH >= h)
        {
            return;
        }

        var width = (uint)Math.Max(1, Math.Round(newW));
        var height = (uint)Math.Max(1, Math.Round(newH));
        if (width != image.Width || height != image.Height)
        {
            image.Resize(new MagickGeometry(width, height) { IgnoreAspectRatio = true });
        }
    }

    private static void Color(IMagickImage<float> image, EditOptions edits)
    {
        if (edits.ConvertToSrgb)
        {
            if (image.ColorSpace == ColorSpace.CMYK && image.GetColorProfile() is null)
            {
                image.ColorSpace = ColorSpace.sRGB;
            }
            else if (image.GetColorProfile() is { } profile && !IsSrgb(profile))
            {
                image.TransformColorSpace(ColorProfiles.SRGB);
            }

            image.RemoveProfile("icc");
        }

        if (edits.Grayscale)
        {
            image.Grayscale();
        }
    }

    private static bool IsSrgb(IColorProfile profile) =>
        profile.Description?.Contains("sRGB", StringComparison.OrdinalIgnoreCase) == true;

    private static void Watermark(IMagickImage<float> image, EditOptions edits, List<string> warnings)
    {
        if (!edits.HasWatermark)
        {
            return;
        }

        var opacity = Math.Clamp(edits.WatermarkOpacity, 10, 100) / 100.0;
        var targetWidth = Math.Max(8.0, image.Width * Math.Clamp(edits.WatermarkSizePercent, 2, 100) / 100.0);
        var margin = (int)Math.Round(image.Width * 0.02);
        var gravity = ToGravity(edits.WatermarkPosition);

        if (!string.IsNullOrWhiteSpace(edits.WatermarkImagePath))
        {
            try
            {
                using var logo = new MagickImage(edits.WatermarkImagePath);
                Stamp(image, logo, targetWidth, opacity, gravity, margin);
            }
            catch (MagickException)
            {
                warnings.Add("The watermark image couldn't be read, so it was skipped.");
            }
        }

        if (!string.IsNullOrWhiteSpace(edits.WatermarkText))
        {
            try
            {
                using var label = RenderText(edits.WatermarkText.Trim(), edits.WatermarkColor);
                Stamp(image, label, targetWidth, opacity, gravity, margin);
            }
            catch (MagickException)
            {
                warnings.Add("The watermark text couldn't be drawn, so it was skipped.");
            }
        }
    }

    private static MagickImage RenderText(string text, string color)
    {
        // "label:" treats a leading @ as "read this file" and % as a property escape.
        var safe = text.Replace("%", "%%");
        if (safe.StartsWith('@'))
        {
            safe = "\u200B" + safe;
        }

        var settings = new MagickReadSettings
        {
            BackgroundColor = MagickColors.Transparent,
            FillColor = new MagickColor(color),
            FontPointsize = 96,
            Font = "Segoe-UI-Bold",
        };

        return new MagickImage($"label:{safe}", settings);
    }

    private static void Stamp(IMagickImage<float> image, IMagickImage<float> mark, double targetWidth, double opacity, Gravity gravity, int margin)
    {
        // Never let a watermark be taller than the picture.
        var scale = Math.Min(targetWidth / mark.Width, (double)image.Height / mark.Height);
        var width = (uint)Math.Max(1, Math.Round(mark.Width * scale));
        var height = (uint)Math.Max(1, Math.Round(mark.Height * scale));
        mark.Resize(new MagickGeometry(width, height) { IgnoreAspectRatio = true });

        if (opacity < 1)
        {
            mark.Alpha(AlphaOption.Set);
            mark.Evaluate(Channels.Alpha, EvaluateOperator.Multiply, opacity);
        }

        // A grayscale picture can't hold a colored mark; promote it first (pixels are unchanged).
        if (image.ColorSpace is ColorSpace.Gray or ColorSpace.LinearGray && mark.ColorSpace is not (ColorSpace.Gray or ColorSpace.LinearGray))
        {
            image.ColorSpace = ColorSpace.sRGB;
        }

        image.Composite(mark, gravity, margin, margin, CompositeOperator.Over);
    }

    private static Gravity ToGravity(WatermarkPosition position) => position switch
    {
        WatermarkPosition.TopLeft => Gravity.Northwest,
        WatermarkPosition.TopCenter => Gravity.North,
        WatermarkPosition.TopRight => Gravity.Northeast,
        WatermarkPosition.MiddleLeft => Gravity.West,
        WatermarkPosition.Center => Gravity.Center,
        WatermarkPosition.MiddleRight => Gravity.East,
        WatermarkPosition.BottomLeft => Gravity.Southwest,
        WatermarkPosition.BottomCenter => Gravity.South,
        _ => Gravity.Southeast,
    };
}
