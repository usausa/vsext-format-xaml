namespace BeaverKnife.FormatXaml.Core.Cli;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Tools.Files;

public sealed class TargetDiscoveryTests
{
    [Fact]
    public void DirectoriesAreSearchedRecursively()
    {
        using var temp = CreateTree();

        var diagnostics = new List<Diagnostic>();
        var targets = new TargetDiscovery(temp.Path, []).Discover(["."], diagnostics);

        Assert.Empty(diagnostics);
        Assert.Equal(["App.xaml", "Views/.hidden/Hidden.xaml", "Views/MainPage.xaml", "Views/MainView.AXAML"], ToDisplay(temp, targets));
    }

    [Fact]
    public void ExplicitFileBypassesDefaultExclusion()
    {
        using var temp = CreateTree();

        var diagnostics = new List<Diagnostic>();
        var targets = new TargetDiscovery(temp.Path, []).Discover(["bin/Generated.xaml"], diagnostics);

        Assert.Empty(diagnostics);
        Assert.Equal(["bin/Generated.xaml"], ToDisplay(temp, targets));
    }

    [Fact]
    public void ExcludePatternIsApplied()
    {
        using var temp = CreateTree();

        var diagnostics = new List<Diagnostic>();
        var targets = new TargetDiscovery(temp.Path, ["Views/**"]).Discover(["."], diagnostics);

        Assert.Empty(diagnostics);
        Assert.Equal(["App.xaml"], ToDisplay(temp, targets));
    }

    [Fact]
    public void ExcludedExplicitFileIsReported()
    {
        using var temp = CreateTree();

        var diagnostics = new List<Diagnostic>();
        var targets = new TargetDiscovery(temp.Path, ["*.xaml"]).Discover(["App.xaml"], diagnostics);

        Assert.Empty(targets);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("App.xaml", diagnostic.Location?.Path);
    }

    [Fact]
    public void DuplicatesAreRemoved()
    {
        using var temp = CreateTree();

        var diagnostics = new List<Diagnostic>();
        var targets = new TargetDiscovery(temp.Path, []).Discover(["App.xaml", ".", "App.xaml"], diagnostics);

        Assert.Equal(4, targets.Count);
    }

    [Fact]
    public void MissingPathIsReported()
    {
        using var temp = CreateTree();

        var diagnostics = new List<Diagnostic>();
        new TargetDiscovery(temp.Path, []).Discover(["Missing"], diagnostics);

        Assert.Equal(DiagnosticCodes.NoTarget, Assert.Single(diagnostics).Code);
    }

    private static TempDirectory CreateTree()
    {
        var temp = new TempDirectory();
        temp.Write("App.xaml", "<Application />");
        temp.Write("Views/MainPage.xaml", "<Page />");
        temp.Write("Views/MainView.AXAML", "<UserControl />");
        temp.Write("Views/.hidden/Hidden.xaml", "<Page />");
        temp.Write("Views/MainPage.xaml.cs", "class A;");
        temp.Write("bin/Generated.xaml", "<Page />");
        temp.Write("obj/Generated.xaml", "<Page />");
        temp.Write(".git/Page.xaml", "<Page />");
        return temp;
    }

    private static List<string> ToDisplay(TempDirectory temp, IEnumerable<string> paths) =>
        paths.Select(x => PathDisplay.ToDisplay(x, temp.Path)).ToList();
}
