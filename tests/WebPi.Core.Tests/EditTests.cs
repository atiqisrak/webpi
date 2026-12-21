using ImageMagick;
using WebPi.Core.Conversion;
using WebPi.Core.Formats;

namespace WebPi.Core.Tests;

public class EditTests
{
    private static MagickImage Run(TempFolder temp, uint w, uint h, EditOptions edits, string format = "png", MagickColor? fill = null)
    {
        using var src = new MagickImage(fill ?? MagickColors.CornflowerBlue, w, h);
        var path = temp.File("in.png");
        src.Write(path, MagickFormat.Png);

        var options = new ConversionOptions { Target = FormatRegistry.FindById(format)!, Edits = edits };
        var preview = new ImageConverter().Preview(path, options);
        return new MagickImage(preview.Data);
    }

    [Theory]
    [InlineData(90, 48, 64)]
    [InlineData(180, 64, 48)]
    [InlineData(270, 48, 64)]
    [InlineData(360, 64, 48)]
    public void Rotate_ChangesDimensions(int degrees, uint expectedW, uint expectedH)
    {
        using var temp = new TempFolder();
        using var result = Run(temp, 64, 48, new EditOptions { RotateDegrees = degrees });
        Assert.Equal(expectedW, result.Width);
        Assert.Equal(expectedH, result.Height);
    }

    [Fact]
    public void Flip_MovesPixels()
    {
        using var temp = new TempFolder();
        using var src = new MagickImage(MagickColors.Blue, 20, 10);
        src.Settings.FillColor = MagickColors.Red;
        src.Draw(new ImageMagick.Drawing.Drawables().FillColor(MagickColors.Red).Rectangle(0, 0, 4, 9));
        src.Write(temp.File("in.png"), MagickFormat.Png);

        var options = new ConversionOptions { Target = FormatRegistry.FindById("png")!, Edits = new EditOptions { FlipHorizontal = true } };
        using var result = new MagickImage(new ImageConverter().Preview(temp.File("in.png"), options).Data);

        using var pixels = result.GetPixels();
        Assert.Equal(MagickColors.Red, pixels.GetPixel(19, 5).ToColor());
        Assert.Equal(MagickColors.Blue, pixels.GetPixel(0, 5).ToColor());
    }

    [Theory]
    [InlineData(1, 1, 48, 48)]
    [InlineData(16, 9, 64, 36)]
    [InlineData(1, 2, 24, 48)]
    public void Crop_ToAspectRatio(double aw, double ah, uint expectedW, uint expectedH)
    {
        using var temp = new TempFolder();
        using var result = Run(temp, 64, 48, new EditOptions { CropAspectWidth = aw, CropAspectHeight = ah });
        Assert.Equal(expectedW, result.Width);
        Assert.Equal(expectedH, result.Height);
    }

    [Theory]
    [InlineData(ResizeMode.Percent, 0, 0, 50.0, 100u, 60u)]
    [InlineData(ResizeMode.Width, 50, 0, 100.0, 50u, 30u)]
    [InlineData(ResizeMode.Height, 0, 30, 100.0, 50u, 30u)]
    [InlineData(ResizeMode.Fit, 40, 40, 100.0, 40u, 24u)]
    [InlineData(ResizeMode.Exact, 30, 30, 100.0, 30u, 30u)]
    public void Resize_Modes(ResizeMode mode, int w, int h, double percent, uint expectedW, uint expectedH)
    {
        using var temp = new TempFolder();
        using var result = Run(temp, 200, 120, new EditOptions { Resize = mode, ResizeWidth = w, ResizeHeight = h, ResizePercent = percent });
        Assert.Equal(expectedW, result.Width);
        Assert.Equal(expectedH, result.Height);
    }

    [Fact]
    public void Resize_OnlyShrink_NeverEnlarges()
    {
        using var temp = new TempFolder();
        using var kept = Run(temp, 100, 60, new EditOptions { Resize = ResizeMode.Width, ResizeWidth = 400, OnlyShrink = true });
        Assert.Equal(100u, kept.Width);

        using var grown = Run(temp, 100, 60, new EditOptions { Resize = ResizeMode.Width, ResizeWidth = 400, OnlyShrink = false });
        Assert.Equal(400u, grown.Width);
    }

    [Fact]
    public void Resize_WithoutASize_DoesNothing()
    {
        using var temp = new TempFolder();
        using var result = Run(temp, 100, 60, new EditOptions { Resize = ResizeMode.Width, ResizeWidth = 0 });
        Assert.Equal(100u, result.Width);
    }

    [Fact]
    public void Grayscale_RemovesColor()
    {
        using var temp = new TempFolder();
        using var result = Run(temp, 20, 20, new EditOptions { Grayscale = true });
        using var pixels = result.GetPixels();
        var c = pixels.GetPixel(5, 5).ToColor()!;
        Assert.Equal(c.R, c.G);
        Assert.Equal(c.G, c.B);
    }

    [Fact]
    public void Watermark_Image_LandsInTheChosenCorner()
    {
        using var temp = new TempFolder();
        using (var logo = new MagickImage(MagickColors.Red, 40, 40))
        {
            logo.Write(temp.File("logo.png"), MagickFormat.Png);
        }

        var edits = new EditOptions
        {
            WatermarkImagePath = temp.File("logo.png"),
            WatermarkPosition = WatermarkPosition.BottomRight,
            WatermarkOpacity = 100,
            WatermarkSizePercent = 20,
        };
        using var result = Run(temp, 200, 200, edits, fill: MagickColors.White);
        using var pixels = result.GetPixels();

        var corner = pixels.GetPixel(180, 180).ToColor()!;
        Assert.True(corner.R > 200 && corner.G < 60, $"expected red in bottom-right, got {corner}");

        var opposite = pixels.GetPixel(10, 10).ToColor()!;
        Assert.True(opposite.G > 200, "top-left should be untouched");
    }

    [Fact]
    public void Watermark_Text_DrawsPixels()
    {
        using var temp = new TempFolder();
        var edits = new EditOptions
        {
            WatermarkText = "© WebPi 100%",
            WatermarkColor = "#000000",
            WatermarkPosition = WatermarkPosition.Center,
            WatermarkOpacity = 100,
            WatermarkSizePercent = 60,
        };
        using var result = Run(temp, 400, 200, edits, fill: MagickColors.White);

        // Some pixel near the centre must no longer be pure white.
        using var pixels = result.GetPixels();
        var changed = false;
        for (var x = 100; x < 300 && !changed; x++)
        {
            for (var y = 80; y < 120 && !changed; y++)
            {
                changed = pixels.GetPixel(x, y).ToColor()!.R < 200;
            }
        }

        Assert.True(changed, "text watermark left no visible pixels");
    }

    [Fact]
    public void Watermark_MissingImage_WarnsInsteadOfFailing()
    {
        using var temp = new TempFolder();
        using var src = new MagickImage(MagickColors.White, 50, 50);
        src.Write(temp.File("in.png"), MagickFormat.Png);

        var options = new ConversionOptions
        {
            Target = FormatRegistry.FindById("png")!,
            Edits = new EditOptions { WatermarkImagePath = temp.File("nope.png") },
        };
        var preview = new ImageConverter().Preview(temp.File("in.png"), options);
        Assert.Contains(preview.Warnings, w => w.Contains("watermark"));
    }

    [Fact]
    public void Edits_ReachTheRealOutput_AndTheFileName()
    {
        using var temp = new TempFolder();
        using var src = new MagickImage(MagickColors.CornflowerBlue, 200, 100);
        src.Write(temp.File("in.png"), MagickFormat.Png);

        var options = new ConversionOptions
        {
            Target = FormatRegistry.FindById("jpg")!,
            Edits = new EditOptions { Resize = ResizeMode.Width, ResizeWidth = 50 },
        };
        var result = new ImageConverter().Convert(temp.File("in.png"), 1, options,
            new OutputOptions { NamingTemplate = "{name}-{width}x{height}" }, new OutputPathPlanner(ConflictMode.Rename));

        Assert.Equal(ConversionStatus.Succeeded, result.Status);
        Assert.EndsWith("in-50x25.jpg", result.OutputPaths[0]);
        using var output = new MagickImage(result.OutputPaths[0]);
        Assert.Equal(50u, output.Width);
    }
}
