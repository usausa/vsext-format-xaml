namespace BeaverKnife.FormatXaml.Core.Configuration;

using System.Text;
using System.Text.RegularExpressions;

public sealed class GlobPattern
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    private readonly Regex regex;

    private readonly bool matchSegment;

    public GlobPattern(string pattern)
        : this(pattern, OperatingSystem.IsWindows())
    {
    }

    public GlobPattern(string pattern, bool ignoreCase)
    {
        Pattern = pattern;
        var normalized = Normalize(pattern).Trim('/');
        matchSegment = !normalized.Contains('/', StringComparison.Ordinal);
        var body = ToRegex(normalized);
        var options = RegexOptions.CultureInvariant | (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None);
        regex = new Regex(matchSegment ? "^" + body + "$" : "^" + body + "(/.*)?$", options, MatchTimeout);
    }

    public string Pattern { get; }

    public bool IsMatch(string relativePath)
    {
        var path = Normalize(relativePath).Trim('/');
        if (!matchSegment)
        {
            return regex.IsMatch(path);
        }

        foreach (var segment in path.Split('/'))
        {
            if (regex.IsMatch(segment))
            {
                return true;
            }
        }

        return false;
    }

    private static string Normalize(string value)
    {
        var path = value.Replace('\\', '/');
        return path.StartsWith("./", StringComparison.Ordinal) ? path[2..] : path;
    }

    private static string ToRegex(string pattern)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '*')
            {
                if ((i + 1 < pattern.Length) && (pattern[i + 1] == '*'))
                {
                    i++;
                    if ((i + 1 < pattern.Length) && (pattern[i + 1] == '/'))
                    {
                        i++;
                        builder.Append("(.*/)?");
                    }
                    else
                    {
                        builder.Append(".*");
                    }
                }
                else
                {
                    builder.Append("[^/]*");
                }
            }
            else if (c == '?')
            {
                builder.Append("[^/]");
            }
            else
            {
                builder.Append(Regex.Escape(c.ToString()));
            }
        }

        return builder.ToString();
    }
}
