using ImageMagick;
using ImageMagick.Drawing;
using WebPi.Core.Conversion;
using WebPi.Core.Formats;
using WebPi.Core.Imaging;

namespace WebPi.Core.Tests;

public class ConverterTests
{
    private static string MakePng(TempFolder temp, string name, uint width = 64, uint height = 48, bool transparent = false)
    {
        using var image = new MagickImage(transparent ? MagickColors.Transparent : MagickColors.CornflowerBlue, width, height);
        if (transparent)
        {
            image.Draw(new Drawables().FillColor(MagickColors.Red).Rectangle(0, 0, width / 2.0, height / 2.0));
        }

        var path = temp.File(name);
        image.Write(path, MagickFormat.Png);
        return path;
    }

    private static ConversionResult Convert(string source, string formatId, Func<ConversionOptions, ConversionOptions>? tweak = null, OutputOptions? output = null)
    {
        var options = new ConversionOptions { Target = FormatRegistry.FindById(formatId)! };
        options = tweak?.Invoke(options) ?? options;
        return new ImageConverter().Convert(source, 1, options, output ?? new OutputOptions(), new OutputPathPlanner(ConflictMode.Rename));
    }

    [Theory]
    [InlineData("jpg")]
    [InlineData("webp")]
    [InlineData("png")]
    public void Preview_MatchesTheFileConvertWrites(string formatId)
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "in.png", 200, 120);
        var options = new ConversionOptions { Target = FormatRegistry.FindById(formatId)!, Quality = 70 };
        var converter = new ImageConverter();

        var preview = converter.Preview(source, options);
        var result = converter.Convert(source, 1, options, new OutputOptions(), new OutputPathPlanner(ConflictMode.Rename));

        Assert.Equal(200u, preview.Width);
        Assert.Equal(120u, preview.Height);
        Assert.False(preview.IsApproximate);
        Assert.Equal(new FileInfo(result.OutputPaths[0]).Length, preview.Bytes);
    }

    [Fact]
    public void Preview_WritesNothingToDisk()
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "in.png");
        var before = Directory.GetFiles(temp.Path).Length;

        new ImageConverter().Preview(source, new ConversionOptions { Target = FormatRegistry.FindById("webp")! });

        Assert.Equal(before, Directory.GetFiles(temp.Path).Length);
    }

    [Fact]
    public void Registry_ExposesCommonWritableFormats()
    {
        var writable = FormatRegistry.Writable.Select(f => f.Id).ToHashSet();
        foreach (var id in new[] { "jpg", "png", "webp", "avif", "jxl", "gif", "tiff", "ico", "bmp", "pdf" })
        {
            Assert.Contains(id, writable);
        }

        Assert.False(FormatRegistry.FindById("heic")!.CanWrite);
        Assert.True(FormatRegistry.FindById("heic")!.CanRead);
        Assert.Equal("jpg", FormatRegistry.FindByExtension(@"C:\x\photo.JPEG")!.Id);
        Assert.True(FormatRegistry.IsSupportedInput("raw.CR2"));
        Assert.False(FormatRegistry.IsSupportedInput("notes.txt"));
    }

    [Theory]
    [InlineData("jpg", MagickFormat.Jpeg)]
    [InlineData("webp", MagickFormat.WebP)]
    [InlineData("avif", MagickFormat.Avif)]
    [InlineData("jxl", MagickFormat.Jxl)]
    [InlineData("gif", MagickFormat.Gif)]
    [InlineData("bmp", MagickFormat.Bmp)]
    [InlineData("tiff", MagickFormat.Tiff)]
    [InlineData("tga", MagickFormat.Tga)]
    [InlineData("qoi", MagickFormat.Qoi)]
    [InlineData("jp2", MagickFormat.Jp2)]
    [InlineData("psd", MagickFormat.Psd)]
    [InlineData("pdf", MagickFormat.Pdf)]
    public void Converts_PngToEveryTarget(string formatId, MagickFormat expected)
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "in.png");

        var result = Convert(source, formatId);

        Assert.Equal(ConversionStatus.Succeeded, result.Status);
        var output = Assert.Single(result.OutputPaths);
        Assert.True(File.Exists(output));
        Assert.EndsWith(FormatRegistry.FindById(formatId)!.DefaultExtension, output);

        if (formatId != "pdf") // reading PDFs back needs Ghostscript
        {
            var info = new MagickImageInfo(output);
            Assert.Equal(expected, info.Format);
            Assert.Equal(64u, info.Width);
        }
    }

    [Fact]
    public void FlattensTransparencyForJpg()
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "alpha.png", transparent: true);

        var result = Convert(source, "jpg", o => o with { BackgroundColor = "#00FF00" });

        using var image = new MagickImage(result.OutputPaths[0]);
        Assert.False(image.HasAlpha);
        var corner = image.GetPixels().GetPixel(60, 40).ToColor()!;
        Assert.True(corner.G > 60000 && corner.R < 5000, $"Expected green background, got {corner}");
    }

    [Fact]
    public void IcoContainsMultipleSquareSizes()
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "logo.png", 300, 200, transparent: true);

        var result = Convert(source, "ico");

        using var icons = new MagickImageCollection(result.OutputPaths[0]);
        var sizes = icons.Select(i => i.Width).OrderDescending().ToList();
        Assert.Equal([256u, 128u, 64u, 48u, 32u, 16u], sizes);
        Assert.All(icons, i => Assert.Equal(i.Width, i.Height));
    }

    [Fact]
    public void AnimatedGifStaysAnimatedAsWebP_AndBecomesFirstFrameAsPng()
    {
        using var temp = new TempFolder();
        var gif = temp.File("anim.gif");
        using (var frames = new MagickImageCollection())
        {
            frames.Add(new MagickImage(MagickColors.Red, 32, 32) { AnimationDelay = 10 });
            frames.Add(new MagickImage(MagickColors.Blue, 32, 32) { AnimationDelay = 10 });
            frames.Add(new MagickImage(MagickColors.Green, 32, 32) { AnimationDelay = 10 });
            frames.Write(gif);
        }

        var webp = Convert(gif, "webp");
        using (var back = new MagickImageCollection(webp.OutputPaths[0]))
        {
            Assert.Equal(3, back.Count);
        }

        var png = Convert(gif, "png");
        Assert.Equal(ConversionStatus.Succeeded, png.Status);
        Assert.Single(png.OutputPaths);
        Assert.Contains(png.Warnings, w => w.Contains("first frame"));
    }

    [Fact]
    public void MultiPageTiffToPng_WritesOneFilePerPage()
    {
        using var temp = new TempFolder();
        var tiff = temp.File("doc.tiff");
        using (var pages = new MagickImageCollection())
        {
            pages.Add(new MagickImage(MagickColors.White, 20, 20));
            pages.Add(new MagickImage(MagickColors.Black, 20, 20));
            pages.Write(tiff);
        }

        var result = Convert(tiff, "png");

        Assert.Equal(2, result.OutputPaths.Count);
        Assert.EndsWith("doc-1.png", result.OutputPaths[0]);
        Assert.EndsWith("doc-2.png", result.OutputPaths[1]);
    }

    [Fact]
    public void RemovePrivate_DropsGpsButKeepsDescription()
    {
        using var temp = new TempFolder();
        var source = temp.File("geo.jpg");
        using (var image = new MagickImage(MagickColors.Gray, 40, 40))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.GPSLatitude, [new Rational(51, 1), new Rational(30, 1), new Rational(0, 1)]);
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            exif.SetValue(ExifTag.ImageDescription, "A grey square");
            exif.SetValue(ExifTag.SerialNumber, "SN-12345");
            image.SetProfile(exif);
            image.Write(source, MagickFormat.Jpeg);
        }

        var result = Convert(source, "webp", o => o with { Metadata = MetadataMode.RemovePrivate });

        using var output = new MagickImage(result.OutputPaths[0]);
        var outExif = output.GetExifProfile()!;
        Assert.Null(outExif.GetValue(ExifTag.GPSLatitude));
        Assert.Null(outExif.GetValue(ExifTag.SerialNumber));
        Assert.Equal("A grey square", outExif.GetValue(ExifTag.ImageDescription)?.Value);
    }

    [Fact]
    public void RemoveAll_StripsExif()
    {
        using var temp = new TempFolder();
        var source = temp.File("meta.jpg");
        using (var image = new MagickImage(MagickColors.Gray, 40, 40))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Artist, "Someone");
            image.SetProfile(exif);
            image.Write(source, MagickFormat.Jpeg);
        }

        var result = Convert(source, "jpg", o => o with { Metadata = MetadataMode.RemoveAll });

        using var output = new MagickImage(result.OutputPaths[0]);
        Assert.Null(output.GetExifProfile());
    }

    [Fact]
    public void OutputOptions_SubfolderAndTemplate()
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "shot.png");
        var outDir = temp.File("out");

        var result = Convert(source, "webp", output: new OutputOptions
        {
            Directory = outDir,
            FormatSubfolder = true,
            NamingTemplate = "{name}_{width}x{height}",
        });

        Assert.Equal(Path.Combine(outDir, "webp", "shot_64x48.webp"), result.OutputPaths[0]);
        Assert.Empty(Directory.GetFiles(Path.Combine(outDir, "webp"), "*.tmp"));
    }

    [Fact]
    public void LosslessWebPIsPixelExact()
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "exact.png", transparent: true);

        var result = Convert(source, "webp", o => o with { Lossless = true });

        using var a = new MagickImage(source);
        using var b = new MagickImage(result.OutputPaths[0]);
        Assert.Equal(0, a.Compare(b, ErrorMetric.Absolute));
    }

    [Fact]
    public void CorruptFile_FailsWithFriendlyMessage()
    {
        using var temp = new TempFolder();
        var bad = temp.File("broken.jpg");
        File.WriteAllBytes(bad, [0xFF, 0xD8, 0xFF, 0x00, 0x01, 0x02]);

        var result = Convert(bad, "png");

        Assert.Equal(ConversionStatus.Failed, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.DoesNotContain(" @ ", result.Error);
        Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Batch_ConvertsInParallelAndReportsProgress()
    {
        using var temp = new TempFolder();
        var files = Enumerable.Range(0, 12).Select(i => MakePng(temp, $"img{i}.png")).ToList();
        var updates = new List<BatchItemUpdate>();
        var progress = new SynchronousProgress<BatchItemUpdate>(u => { lock (updates) updates.Add(u); });

        var results = await new BatchConverter().RunAsync(files,
            new ConversionOptions { Target = FormatRegistry.FindById("jpg")! }, new OutputOptions(), progress, cancellationToken: TestContext.Current.CancellationToken);

        Assert.All(results, r => Assert.Equal(ConversionStatus.Succeeded, r.Status));
        Assert.Equal(24, updates.Count);
    }

    [Fact]
    public async Task Batch_CancelledBeforeStart_MarksAllCancelled()
    {
        using var temp = new TempFolder();
        var files = Enumerable.Range(0, 3).Select(i => MakePng(temp, $"img{i}.png")).ToList();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var results = await new BatchConverter().RunAsync(files,
            new ConversionOptions { Target = FormatRegistry.FindById("jpg")! }, new OutputOptions(), cancellationToken: cts.Token);

        Assert.All(results, r => Assert.Equal(ConversionStatus.Cancelled, r.Status));
    }

    [Fact]
    public void Inspector_ReadsDetailsAndBuildsThumbnail()
    {
        using var temp = new TempFolder();
        var source = MakePng(temp, "big.png", 800, 400);

        var details = ImageInspector.Inspect(source);
        Assert.Equal(800u, details.Width);
        Assert.Equal("PNG", details.FormatName);

        using var thumb = new MagickImage(ImageInspector.CreateThumbnail(source, 200));
        Assert.Equal(200u, thumb.Width);
        Assert.Equal(100u, thumb.Height);
    }

    private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
