namespace BeaverKnife.FormatXaml.Core.Cli;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Tools.Files;

public sealed class SafeFileWriterTests
{
    private static readonly byte[] Original = [0x31];

    private static readonly byte[] Content = [0x32];

    [Fact]
    public void FileIsReplaced()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);

        var diagnostic = SafeFileWriter.Write(path, Original, Content);

        Assert.Null(diagnostic);
        Assert.Equal(Content, File.ReadAllBytes(path));
        Assert.Equal(["A.xaml"], Directory.GetFiles(temp.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void ConflictIsDetected()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", [0x33]);

        var diagnostic = SafeFileWriter.Write(path, Original, Content);

        Assert.Equal(DiagnosticCodes.Conflict, diagnostic?.Code);
        Assert.Equal([0x33], File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(temp.Path));
    }

    [Fact]
    public void ReadOnlyFileIsNotWritten()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            var diagnostic = SafeFileWriter.Write(path, Original, Content);

            Assert.Equal(DiagnosticCodes.NotWritable, diagnostic?.Code);
            Assert.Equal(Original, File.ReadAllBytes(path));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }
}
