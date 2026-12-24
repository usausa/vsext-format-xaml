namespace BeaverKnife.FormatXaml.Core.Configuration;

public sealed class GlobPatternTests
{
    [Theory]
    [InlineData("obj", "obj/Debug/Page.xaml", true)]
    [InlineData("obj", "src/obj/Page.xaml", true)]
    [InlineData("obj", "object/Page.xaml", false)]
    [InlineData("*.g.xaml", "Views/Page.g.xaml", true)]
    [InlineData("Page?.xaml", "Page1.xaml", true)]
    [InlineData("Page?.xaml", "Page10.xaml", false)]
    [InlineData("Views/*.xaml", "Views/Page.xaml", true)]
    [InlineData("Views/*.xaml", "Views/Sub/Page.xaml", false)]
    [InlineData("Views/**/*.xaml", "Views/Page.xaml", true)]
    [InlineData("Views/**/*.xaml", "Views/A/B/Page.xaml", true)]
    [InlineData("**/Generated/**", "src/Generated/Page.xaml", true)]
    [InlineData("./Views", "Views/Page.xaml", true)]
    [InlineData("./Views", "src/Views/Page.xaml", false)]
    [InlineData("/Views", "Views/Page.xaml", true)]
    [InlineData("/Views", "src/Views/Page.xaml", false)]
    [InlineData("/*.g.xaml", "Page.g.xaml", true)]
    [InlineData("/*.g.xaml", "Views/Page.g.xaml", false)]
    [InlineData("Views/", "Views/Page.xaml", true)]
    [InlineData("Views/", "src/Views/Page.xaml", true)]
    [InlineData("Views", "src\\Views\\Page.xaml", true)]
    [InlineData("a+b", "a+b/Page.xaml", true)]
    [InlineData("a+b", "aab/Page.xaml", false)]
    public void IsMatch(string pattern, string path, bool expected)
    {
        Assert.Equal(expected, new GlobPattern(pattern, false).IsMatch(path));
    }

    [Fact]
    public void CaseSensitivityIsConfigurable()
    {
        Assert.True(new GlobPattern("views", true).IsMatch("Views/Page.xaml"));
        Assert.False(new GlobPattern("views", false).IsMatch("Views/Page.xaml"));
    }
}
