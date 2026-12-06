namespace BeaverKnife.FormatXaml.Tools.Files;

using BeaverKnife.FormatXaml.Core.Diagnostics;

internal static class SafeFileWriter
{
    public static Diagnostic? Write(string path, ReadOnlyMemory<byte> original, byte[] content)
    {
        var info = new FileInfo(path);
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            return CreateDiagnostic(DiagnosticCodes.NotWritable, "Symbolic links are not written.");
        }

        if (info.IsReadOnly)
        {
            return CreateDiagnostic(DiagnosticCodes.NotWritable, "The file is read-only.");
        }

        var temporary = Path.Combine(info.DirectoryName!, "." + info.Name + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(content);
                stream.Flush(true);
            }

            if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(original.Span))
            {
                return CreateDiagnostic(DiagnosticCodes.Conflict, "The file was changed by another process.");
            }

            if (OperatingSystem.IsWindows())
            {
                File.Replace(temporary, path, null, true);
            }
            else
            {
                File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
                File.Move(temporary, path, true);
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return CreateDiagnostic(DiagnosticCodes.IoError, ex.Message);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static Diagnostic CreateDiagnostic(string code, string message) =>
        new(code, DiagnosticSeverity.Error, message, null, null, null, null);
}
