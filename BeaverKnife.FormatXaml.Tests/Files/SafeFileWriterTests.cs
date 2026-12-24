namespace BeaverKnife.FormatXaml.Core.Files;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;

public sealed class SafeFileWriterTests
{
    private static readonly byte[] Original = [0x31];

    private static readonly byte[] Content = [0x32];

    private static readonly byte[] Other = [0x33];

    [Fact]
    public void FileIsReplaced()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);

        var diagnostic = SafeFileWriter.Write(path, Original, Content);

        Assert.Null(diagnostic);
        AssertFile(temp, path, Content);
    }

    [Fact]
    public void ConflictIsDetected()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Other);

        var diagnostic = SafeFileWriter.Write(path, Original, Content);

        Assert.Equal(DiagnosticCodes.Conflict, diagnostic?.Code);
        AssertFile(temp, path, Other);
    }

    [Fact]
    public void DeletedFileIsConflict()
    {
        using var temp = new TempDirectory();

        var diagnostic = SafeFileWriter.Write(temp.Combine("A.xaml"), Original, Content);

        Assert.Equal(DiagnosticCodes.Conflict, diagnostic?.Code);
        Assert.Empty(Directory.EnumerateFileSystemEntries(temp.Path));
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
            AssertFile(temp, path, Original);
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void OpenFileIsNotWritten()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Open files can be replaced.");

        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var diagnostic = SafeFileWriter.Write(path, Original, Content);

            Assert.Equal(DiagnosticCodes.IoError, diagnostic?.Code);
        }

        AssertFile(temp, path, Original);
    }

    [Fact]
    public void ReplacementIsRetried()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);
        var count = 0;

        var diagnostic = SafeFileWriter.Write(path, Original, Content, (temporary, target, backup) =>
        {
            count++;
            if (count <= 2)
            {
                throw new IOException("Locked.");
            }

            File.Move(target, backup);
            File.Move(temporary, target);
        });

        Assert.Null(diagnostic);
        Assert.Equal(3, count);
        AssertFile(temp, path, Content);
    }

    [Fact]
    public void ConflictIsDetectedBeforeRetry()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);

        var diagnostic = SafeFileWriter.Write(path, Original, Content, static (_, target, _) =>
        {
            File.WriteAllBytes(target, Other);
            throw new IOException("Locked.");
        });

        Assert.Equal(DiagnosticCodes.Conflict, diagnostic?.Code);
        AssertFile(temp, path, Other);
    }

    [Fact]
    public void MovedOriginalIsRestoredBeforeRetry()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);
        var count = 0;

        var diagnostic = SafeFileWriter.Write(path, Original, Content, (temporary, target, backup) =>
        {
            count++;
            File.Move(target, backup);
            if (count == 1)
            {
                throw new IOException("Locked.");
            }

            File.Move(temporary, target);
        });

        Assert.Null(diagnostic);
        Assert.Equal(2, count);
        AssertFile(temp, path, Content);
    }

    [Fact]
    public void MovedOriginalIsRestoredWhenReplacementFails()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);

        var diagnostic = SafeFileWriter.Write(path, Original, Content, static (_, target, backup) =>
        {
            File.Move(target, backup);
            throw new IOException("Locked.");
        });

        Assert.Equal(DiagnosticCodes.IoError, diagnostic?.Code);
        AssertFile(temp, path, Original);
    }

    [Fact]
    public void RemainingBackupIsWarning()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Open files can be deleted.");

        using var temp = new TempDirectory();
        var path = temp.WriteBytes("A.xaml", Original);
        FileStream? reader = null;
        try
        {
            var diagnostic = SafeFileWriter.Write(path, Original, Content, (temporary, target, backup) =>
            {
                File.Move(target, backup);
                File.Move(temporary, target);
                reader = new FileStream(backup, FileMode.Open, FileAccess.Read, FileShare.Read);
            });

            Assert.Equal(DiagnosticCodes.IoError, diagnostic?.Code);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic?.Severity);
            Assert.Equal(Content, File.ReadAllBytes(path));
        }
        finally
        {
            reader?.Dispose();
        }
    }

    private static void AssertFile(TempDirectory temp, string path, byte[] expected)
    {
        Assert.Equal(expected, File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(temp.Path));
    }
}
