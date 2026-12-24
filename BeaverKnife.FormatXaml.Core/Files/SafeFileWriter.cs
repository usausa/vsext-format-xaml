namespace BeaverKnife.FormatXaml.Core.Files;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public static class SafeFileWriter
{
    private const int FirstRetryDelay = 10;

    private const int LastRetryDelay = 320;

    public static Diagnostic? Write(string path, ReadOnlyMemory<byte> original, ReadOnlyMemory<byte> content) =>
        Write(path, original, content, Replace);

    internal static Diagnostic? Write(string path, ReadOnlyMemory<byte> original, ReadOnlyMemory<byte> content, Action<string, string, string> replace)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            return CreateDiagnostic(DiagnosticCodes.Conflict, "The file was deleted by another process.");
        }

        if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            return CreateDiagnostic(DiagnosticCodes.NotWritable, "Symbolic links are not written.");
        }

        if (info.IsReadOnly)
        {
            return CreateDiagnostic(DiagnosticCodes.NotWritable, "The file is read-only.");
        }

        var name = Path.Combine(info.DirectoryName!, "." + info.Name + "." + Guid.NewGuid().ToString("N"));
        var temporary = name + ".tmp";
        var backup = name + ".bak";
        Diagnostic? diagnostic = null;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(content.Span);
                stream.Flush(true);
            }

            Retry(() =>
            {
                Restore(path, backup);
                if (File.ReadAllBytes(path).AsSpan().SequenceEqual(original.Span))
                {
                    replace(temporary, path, backup);
                }
                else
                {
                    diagnostic = CreateDiagnostic(DiagnosticCodes.Conflict, "The file was changed by another process.");
                }
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            diagnostic = CreateDiagnostic(DiagnosticCodes.IoError, ex.Message);
        }

        try
        {
            Retry(() =>
            {
                Restore(path, backup);
                File.Delete(temporary);
                File.Delete(backup);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            diagnostic ??= CreateDiagnostic(DiagnosticCodes.IoError, ex.Message) with { Severity = DiagnosticSeverity.Warning };
        }

        return diagnostic;
    }

    private static void Replace(string temporary, string path, string backup)
    {
        if (OperatingSystem.IsWindows())
        {
            File.Replace(temporary, path, backup, true);
        }
        else
        {
            File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
            File.Move(temporary, path, true);
        }
    }

    private static void Restore(string path, string backup)
    {
        if (!File.Exists(path) && File.Exists(backup))
        {
            File.Move(backup, path);
        }
    }

    private static void Retry(Action action)
    {
        for (var delay = FirstRetryDelay; ; delay *= 2)
        {
            try
            {
                action();
                return;
            }
            catch (IOException) when (delay <= LastRetryDelay)
            {
                Thread.Sleep(delay);
            }
        }
    }

    private static Diagnostic CreateDiagnostic(string code, string message) =>
        new(code, DiagnosticSeverity.Error, message, null, null, null, null);
}
