namespace BeaverKnife.FormatXaml.Core.Files;

public sealed class TargetFilesTests
{
    private static readonly string Root = Path.GetFullPath("/work");

    private static readonly string Project = Combine("App");

    [Theory]
    [InlineData("A.xaml", true)]
    [InlineData("A.axaml", true)]
    [InlineData("A.XAML", true)]
    [InlineData("A.xaml.cs", false)]
    [InlineData("A.xml", false)]
    public void ExtensionDecidesTarget(string path, bool expected)
    {
        Assert.Equal(expected, TargetFiles.IsTarget(path));
    }

    [Fact]
    public void FilesAreSortedWithoutDuplicates()
    {
        var selection = Select(null, File("App", "B.xaml"), File("App", "A.axaml"), File("App", "A.cs"), File("App", "b.XAML"), File("Lib", "C.xaml"));

        Assert.Equal([Combine("App", "A.axaml"), Combine("App", "B.xaml"), Combine("Lib", "C.xaml")], selection.Files);
        Assert.Empty(selection.Outside);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    public void FolderSelectsFilesBelow(string suffix)
    {
        var folder = Combine("app", "views") + suffix;

        var selection = Select(folder, File("App", "A.xaml"), File("App", "Views", "B.xaml"), File("App", "Views", "Sub", "C.xaml"), File("App", "Views2", "D.xaml"));

        Assert.Equal([Combine("App", "Views", "B.xaml"), Combine("App", "Views", "Sub", "C.xaml")], selection.Files);
    }

    [Fact]
    public void LinkedFileIsSelectedByDisplayedFolder()
    {
        var file = new ProjectFile(Combine("Shared", "A.xaml"), Path.Combine("Links", "A.xaml"), Project);

        Assert.Equal([Combine("Shared", "A.xaml")], Select(Combine("App", "Links"), file).Files);
        Assert.Empty(Select(Combine("Shared"), file).Files);
    }

    [Fact]
    public void FileOutsideRootsIsSeparated()
    {
        var outside = Path.GetFullPath("/work2/A.xaml");

        var selection = Select(null, new ProjectFile(outside, "A.xaml", Project), File("App", "B.xaml"));

        Assert.Equal([Combine("App", "B.xaml")], selection.Files);
        Assert.Equal([outside], selection.Outside);
    }

    [Theory]
    [InlineData("App/Shared", "App/Shared/A.xaml")]
    [InlineData("App/Shared", "App/Shared/Views/A.xaml")]
    [InlineData("App/A.xaml", "App/A.xaml")]
    public void FileBehindLinkIsSeparated(string link, string path)
    {
        var linked = Combine(path.Split('/'));

        var selection = TargetFiles.Select([new ProjectFile(linked, null, Project), File("App", "B.xaml")], null, [Root], x => x == Combine(link.Split('/')));

        Assert.Equal([Combine("App", "B.xaml")], selection.Files);
        Assert.Equal([linked], selection.Outside);
    }

    [Fact]
    public void LinkAboveProjectIsAllowed()
    {
        var selection = TargetFiles.Select([File("App", "A.xaml")], null, [Root, Project], static x => x == Project);

        Assert.Equal([Combine("App", "A.xaml")], selection.Files);
        Assert.Empty(selection.Outside);
    }

    [Fact]
    public void DriveRootContainsAllFiles()
    {
        var selection = TargetFiles.Select([File("App", "A.xaml")], null, [Path.GetPathRoot(Root)!]);

        Assert.Equal([Combine("App", "A.xaml")], selection.Files);
    }

    private static TargetSelection Select(string? folder, params ProjectFile[] files) => TargetFiles.Select(files, folder, [Root]);

    private static ProjectFile File(params string[] names) => new(Combine(names), null, Project);

    private static string Combine(params string[] names) => Path.Combine([Root, .. names]);
}
