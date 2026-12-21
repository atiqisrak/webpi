using WebPi.Core.Conversion;

namespace WebPi.Core.Tests;

public class NamingAndPlanningTests
{
    private static readonly NamingContext Context = new(@"C:\pics\Holiday Photo.HEIC", "webp", 1920, 1080, 7, new DateTime(2026, 10, 4));

    [Theory]
    [InlineData("{name}", "Holiday Photo")]
    [InlineData("{name}_{width}x{height}", "Holiday Photo_1920x1080")]
    [InlineData("{index:3}-{format}", "007-webp")]
    [InlineData("{date}_{ext}", "2026-10-04_heic")]
    [InlineData("{date:yyyyMMdd}", "20261004")]
    [InlineData("a<b>c", "a_b_c")]
    [InlineData("", "Holiday Photo")]
    [InlineData("   ", "Holiday Photo")]
    public void Expand_ProducesSafeNames(string template, string expected)
    {
        Assert.Equal(expected, NamingTemplate.Expand(template, Context));
    }

    [Fact]
    public void Validate_RejectsUnknownTokensAndFolders()
    {
        Assert.Null(NamingTemplate.Validate("{name}_{width}"));
        Assert.NotNull(NamingTemplate.Validate("{nope}"));
        Assert.NotNull(NamingTemplate.Validate(@"sub\{name}"));
    }

    [Fact]
    public void Planner_RenamesOnConflictWithinBatchAndOnDisk()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("a.webp"), "existing");
        var planner = new OutputPathPlanner(ConflictMode.Rename);

        Assert.Equal(temp.File("a (2).webp"), planner.Reserve(temp.File("a.webp"), temp.File("a.png")));
        Assert.Equal(temp.File("a (3).webp"), planner.Reserve(temp.File("a.webp"), temp.File("a.jpg")));
        Assert.Equal(temp.File("b.webp"), planner.Reserve(temp.File("b.webp"), temp.File("b.png")));
    }

    [Fact]
    public void Planner_SkipAndOverwrite()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("a.webp"), "existing");

        Assert.Null(new OutputPathPlanner(ConflictMode.Skip).Reserve(temp.File("a.webp"), temp.File("a.png")));
        Assert.Equal(temp.File("a.webp"), new OutputPathPlanner(ConflictMode.Overwrite).Reserve(temp.File("a.webp"), temp.File("a.png")));
    }

    [Fact]
    public void Planner_NeverOverwritesTheSource()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("a.png"), "original");

        var chosen = new OutputPathPlanner(ConflictMode.Overwrite).Reserve(temp.File("a.png"), temp.File("a.png"));
        Assert.Equal(temp.File("a (2).png"), chosen);
    }
}
