namespace WebPi.Core.Conversion;

public enum ResizeMode
{
    None,

    /// <summary>Scale both sides by a percentage.</summary>
    Percent,

    /// <summary>Fit inside Width × Height, keeping proportions.</summary>
    Fit,

    /// <summary>Set the width; height follows.</summary>
    Width,

    /// <summary>Set the height; width follows.</summary>
    Height,

    /// <summary>Exactly Width × Height, stretching if needed.</summary>
    Exact,
}

public enum WatermarkPosition
{
    TopLeft, TopCenter, TopRight,
    MiddleLeft, Center, MiddleRight,
    BottomLeft, BottomCenter, BottomRight,
}

/// <summary>Changes applied to the pixels before encoding. All off by default.</summary>
public sealed record EditOptions
{
    // ----- Rotate & flip -----

    /// <summary>Clockwise rotation: 0, 90, 180 or 270.</summary>
    public int RotateDegrees { get; init; }

    public bool FlipHorizontal { get; init; }

    public bool FlipVertical { get; init; }

    // ----- Crop -----

    /// <summary>Centered crop to this aspect ratio (e.g. 1:1, 16:9). Both must be positive to take effect.</summary>
    public double CropAspectWidth { get; init; }

    public double CropAspectHeight { get; init; }

    // ----- Resize -----

    public ResizeMode Resize { get; init; }

    public int ResizeWidth { get; init; }

    public int ResizeHeight { get; init; }

    public double ResizePercent { get; init; } = 100;

    /// <summary>Never make an image bigger than it already is.</summary>
    public bool OnlyShrink { get; init; } = true;

    // ----- Color -----

    public bool Grayscale { get; init; }

    /// <summary>Convert to sRGB and drop the embedded profile; the safest choice for the web.</summary>
    public bool ConvertToSrgb { get; init; }

    // ----- Watermark -----

    /// <summary>Text to stamp on each image. Empty means no text watermark.</summary>
    public string WatermarkText { get; init; } = "";

    /// <summary>Image (e.g. a logo PNG) to stamp on each image. Empty means none.</summary>
    public string WatermarkImagePath { get; init; } = "";

    public WatermarkPosition WatermarkPosition { get; init; } = WatermarkPosition.BottomRight;

    /// <summary>10–100.</summary>
    public int WatermarkOpacity { get; init; } = 60;

    /// <summary>Watermark size as a percentage of the image width (2–100).</summary>
    public int WatermarkSizePercent { get; init; } = 20;

    public string WatermarkColor { get; init; } = "#FFFFFF";

    public bool HasCrop => CropAspectWidth > 0 && CropAspectHeight > 0;

    public bool HasWatermark => !string.IsNullOrWhiteSpace(WatermarkText) || !string.IsNullOrWhiteSpace(WatermarkImagePath);

    public bool HasAny =>
        RotateDegrees % 360 != 0 || FlipHorizontal || FlipVertical || HasCrop ||
        Resize != ResizeMode.None || Grayscale || ConvertToSrgb || HasWatermark;
}
