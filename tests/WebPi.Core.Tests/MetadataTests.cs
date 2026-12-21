using ImageMagick;
using WebPi.Core.Conversion;
using WebPi.Core.Formats;
using WebPi.Core.Metadata;

namespace WebPi.Core.Tests;

public class MetadataTests
{
    private static string Source(TempFolder temp)
    {
        using var img = new MagickImage(MagickColors.CornflowerBlue, 32, 24);
        var path = temp.File("red-bike_01.png");
        img.Write(path, MagickFormat.Png);
        return path;
    }

    private static string Convert(TempFolder temp, string src, string format, ConversionOptions options)
    {
        var result = new ImageConverter().Convert(src, 1, options, new OutputOptions { Directory = temp.File("out") },
            new OutputPathPlanner(ConflictMode.Rename));
        Assert.Equal(ConversionStatus.Succeeded, result.Status);
        return result.OutputPaths[0];
    }

    [Theory]
    [InlineData("jpg")]
    [InlineData("png")]
    [InlineData("webp")]
    public void AltText_SurvivesConversion_AndReadsBack(string format)
    {
        using var temp = new TempFolder();
        var options = new ConversionOptions
        {
            Target = FormatRegistry.FindById(format)!,
            Metadata = MetadataMode.RemoveAll,
            Descriptive = new MetadataEdits { AltText = "A red bicycle", ExtendedDescription = "Leaning on a wall", Copyright = "(c) Me" },
        };

        var output = Convert(temp, Source(temp), format, options);
        var snap = MetadataReader.Read(output);

        Assert.Equal("A red bicycle", snap.Descriptive.AltText);
        Assert.Equal("Leaning on a wall", snap.Descriptive.ExtendedDescription);
        Assert.Equal("(c) Me", snap.Descriptive.Copyright);
    }

    [Fact]
    public void PerFile_OverridesShared_FieldByField()
    {
        var options = new ConversionOptions
        {
            Target = FormatRegistry.FindById("png")!,
            Descriptive = new MetadataEdits { AltText = "shared", Copyright = "(c) Me" },
            PerFile = new Dictionary<string, MetadataEdits> { ["a.png"] = new() { AltText = "own" } },
        };

        var a = options.DescriptiveFor("a.png");
        Assert.Equal("own", a.AltText);
        Assert.Equal("(c) Me", a.Copyright);
        Assert.Equal("shared", options.DescriptiveFor("b.png").AltText);
    }

    [Fact]
    public void Target_WithoutXmp_WarnsInsteadOfSilentlyDropping()
    {
        using var temp = new TempFolder();
        var options = new ConversionOptions
        {
            Target = FormatRegistry.FindById("bmp")!,
            Descriptive = new MetadataEdits { AltText = "x y" },
        };
        var result = new ImageConverter().Convert(Source(temp), 1, options, new OutputOptions { Directory = temp.File("out") },
            new OutputPathPlanner(ConflictMode.Rename));
        Assert.Contains(result.Warnings, w => w.Contains("can't store alt text"));
    }

    [Fact]
    public void ExistingXmp_IsKept_WhenAltTextAdded()
    {
        using var temp = new TempFolder();
        using var img = new MagickImage(MagickColors.Red, 16, 16);
        XmpWriter.Apply(img, new MetadataEdits { Title = "Keep me" }, canHoldXmp: true);
        var src = temp.File("t.png");
        img.Write(src, MagickFormat.Png);

        var options = new ConversionOptions
        {
            Target = FormatRegistry.FindById("png")!,
            Descriptive = new MetadataEdits { AltText = "New alt" },
        };
        var snap = MetadataReader.Read(Convert(temp, src, "png", options));
        Assert.Equal("Keep me", snap.Descriptive.Title);
        Assert.Equal("New alt", snap.Descriptive.AltText);
    }

    [Theory]
    [InlineData("red-bike_01.png", "red bike 01")]
    [InlineData("IMG_2041.jpg", "IMG 2041")]
    public void FromFileName_Humanizes(string file, string expected) =>
        Assert.Equal(expected, AltTextHints.FromFileName(file));

    [Theory]
    [InlineData("", "No alt text")]
    [InlineData("Image of a dog", "already say")]
    [InlineData("IMG_2041.jpg", "file name")]
    [InlineData("dog", "single word")]
    public void Hints_FlagCommonProblems(string alt, string expectedFragment) =>
        Assert.Contains(AltTextHints.Check(alt), h => h.Contains(expectedFragment, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Hints_AreEmpty_ForGoodAltText() =>
        Assert.Empty(AltTextHints.Check("A red bicycle leaning on a brick wall"));

    [Fact]
    public void Hints_FlagLongText() =>
        Assert.Contains(AltTextHints.Check(new string('a', 10) + " " + new string('b', 200)), h => h.Contains("Long"));
}
