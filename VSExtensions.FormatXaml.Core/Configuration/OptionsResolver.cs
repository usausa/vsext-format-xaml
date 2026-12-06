namespace VSExtensions.FormatXaml.Core.Configuration;

using System.Globalization;

using VSExtensions.FormatXaml.Core.Diagnostics;
using VSExtensions.FormatXaml.Core.Options;
using VSExtensions.FormatXaml.Core.Syntax;

using EditorConfigParser = EditorConfig.Core.EditorConfigParser;
using GlobMatcher = EditorConfig.Core.GlobMatcher;
using GlobMatcherOptions = EditorConfig.Core.GlobMatcherOptions;

public static class OptionsResolver
{
    private const string Unset = "unset";

    private const string Tab = "tab";

    private const string None = "none";

    private static readonly GlobMatcherOptions GlobOptions = new()
    {
        MatchBase = true,
        Dot = true,
        AllowWindowsPaths = true
    };

    private static readonly (string Name, IndentStyle Value)[] IndentStyles =
    [
        ("space", IndentStyle.Space),
        ("tab", IndentStyle.Tab)
    ];

    private static readonly (string Name, WrapMode Value)[] WrapModes =
    [
        ("none", WrapMode.None),
        ("attributes", WrapMode.Attributes)
    ];

    private static readonly (string Name, XamlDialect Value)[] Dialects =
    [
        ("auto", XamlDialect.Auto),
        ("xml", XamlDialect.Xml),
        ("maui11", XamlDialect.Maui11),
        ("avalonia", XamlDialect.Avalonia)
    ];

    private static readonly (string Name, bool Value)[] Booleans =
    [
        ("true", true),
        ("false", false)
    ];

    private static readonly Dictionary<string, ResolvedValue> Defaults = CreateDefaults();

    public static ResolvedConfiguration Resolve(string filePath, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var values = new Dictionary<string, ResolvedValue>(Defaults, StringComparer.OrdinalIgnoreCase);
        var diagnostics = new List<Diagnostic>();

        ApplyEditorConfig(Path.GetFullPath(filePath), values, diagnostics);
        if (overrides is not null)
        {
            ApplyOverrides(overrides, values, diagnostics);
        }

        var options = CreateOptions(values, diagnostics);
        var resolved = EditorConfigKeys.All.Select(x => values[x]).ToList();
        return new ResolvedConfiguration(diagnostics.Count == 0 ? options : null, resolved, diagnostics);
    }

    private static Dictionary<string, ResolvedValue> CreateDefaults()
    {
        var options = FormatterOptions.Default;
        var defaults = new (string Key, string Value)[]
        {
            (EditorConfigKeys.IndentStyle, GetName(IndentStyles, options.IndentStyle)),
            (EditorConfigKeys.IndentSize, FormatNumber(options.IndentSize)),
            (EditorConfigKeys.TabWidth, FormatNumber(options.TabWidth)),
            (EditorConfigKeys.WrapMode, GetName(WrapModes, options.WrapMode)),
            (EditorConfigKeys.MaxAttributesOnOneLine, FormatNumber(options.MaxAttributesOnOneLine)),
            (EditorConfigKeys.MaxAttributesPerLine, options.MaxAttributesPerLine is { } perLine ? FormatNumber(perLine) : None),
            (EditorConfigKeys.FirstAttributeOnSameLine, GetName(Booleans, options.FirstAttributeOnSameLine)),
            (EditorConfigKeys.Dialect, GetName(Dialects, options.Dialect))
        };

        return defaults.ToDictionary(
            static x => x.Key,
            static x => new ResolvedValue(x.Key, x.Value, OptionOrigin.Default, null, null),
            StringComparer.OrdinalIgnoreCase);
    }

    private static void ApplyEditorConfig(string filePath, Dictionary<string, ResolvedValue> values, List<Diagnostic> diagnostics)
    {
        var chain = new EditorConfigParser().GetResolvedChain(filePath);
        var lines = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in chain.Sections.Where(x => GlobMatcher.Create(x.Glob, GlobOptions).IsMatch(filePath)))
        {
            var configPath = Path.Combine(section.EditorConfigFile.Directory, section.EditorConfigFile.FileName);
            foreach (var key in section.Keys)
            {
                if (!IsTarget(key))
                {
                    continue;
                }

                var value = section[key];
                var line = FindLine(GetLines(lines, configPath), key, value);
                if (!values.ContainsKey(key))
                {
                    diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, $"Unknown key '{key}'.", configPath, line));
                    continue;
                }

                values[key] = IsUnset(value) ? Defaults[key] : new ResolvedValue(key, value, OptionOrigin.EditorConfig, configPath, line);
            }
        }
    }

    private static void ApplyOverrides(IReadOnlyDictionary<string, string> overrides, Dictionary<string, ResolvedValue> values, List<Diagnostic> diagnostics)
    {
        foreach (var (key, value) in overrides.OrderBy(static x => x.Key, StringComparer.Ordinal))
        {
            if (!values.ContainsKey(key))
            {
                diagnostics.Add(CreateError(DiagnosticCodes.InvalidArgument, $"Unknown key '{key}'.", null, null));
                continue;
            }

            values[key] = IsUnset(value) ? Defaults[key] : new ResolvedValue(key, value, OptionOrigin.Explicit, null, null);
        }
    }

    private static FormatterOptions CreateOptions(Dictionary<string, ResolvedValue> values, List<Diagnostic> diagnostics)
    {
        var defaults = FormatterOptions.Default;

        var indentSizeValue = values[EditorConfigKeys.IndentSize];
        var useTabWidth = indentSizeValue.Value.Equals(Tab, StringComparison.OrdinalIgnoreCase);
        var indentSize = useTabWidth ? defaults.IndentSize : ParseNumber(indentSizeValue, 1, defaults.IndentSize, diagnostics);

        var tabWidthValue = values[EditorConfigKeys.TabWidth];
        var tabWidth = (tabWidthValue.Origin == OptionOrigin.Default) && !useTabWidth && (indentSizeValue.Origin != OptionOrigin.Default)
            ? indentSize
            : ParseNumber(tabWidthValue, 1, defaults.TabWidth, diagnostics);

        var perLineValue = values[EditorConfigKeys.MaxAttributesPerLine];
        var maxAttributesPerLine = perLineValue.Value.Equals(None, StringComparison.OrdinalIgnoreCase)
            ? (int?)null
            : ParseNumber(perLineValue, 1, 1, diagnostics);

        return new FormatterOptions
        {
            Dialect = ParseName(values[EditorConfigKeys.Dialect], Dialects, defaults.Dialect, diagnostics),
            WrapMode = ParseName(values[EditorConfigKeys.WrapMode], WrapModes, defaults.WrapMode, diagnostics),
            MaxAttributesOnOneLine = ParseNumber(values[EditorConfigKeys.MaxAttributesOnOneLine], 0, defaults.MaxAttributesOnOneLine, diagnostics),
            MaxAttributesPerLine = maxAttributesPerLine,
            FirstAttributeOnSameLine = ParseName(values[EditorConfigKeys.FirstAttributeOnSameLine], Booleans, defaults.FirstAttributeOnSameLine, diagnostics),
            IndentStyle = ParseName(values[EditorConfigKeys.IndentStyle], IndentStyles, defaults.IndentStyle, diagnostics),
            IndentSize = useTabWidth ? tabWidth : indentSize,
            TabWidth = tabWidth
        };
    }

    private static T ParseName<T>(ResolvedValue value, IEnumerable<(string Name, T Value)> table, T fallback, List<Diagnostic> diagnostics)
    {
        foreach (var (name, result) in table)
        {
            if (name.Equals(value.Value, StringComparison.OrdinalIgnoreCase))
            {
                return result;
            }
        }

        diagnostics.Add(CreateInvalidValue(value));
        return fallback;
    }

    private static int ParseNumber(ResolvedValue value, int minimum, int fallback, List<Diagnostic> diagnostics)
    {
        if (Int32.TryParse(value.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && (number >= minimum))
        {
            return number;
        }

        diagnostics.Add(CreateInvalidValue(value));
        return fallback;
    }

    private static Diagnostic CreateInvalidValue(ResolvedValue value)
    {
        var code = value.Origin == OptionOrigin.Explicit ? DiagnosticCodes.InvalidArgument : DiagnosticCodes.InvalidConfiguration;
        return CreateError(code, $"Invalid value '{value.Value}' for '{value.Key}'.", value.Path, value.Line);
    }

    private static Diagnostic CreateError(string code, string message, string? path, int? line)
    {
        return new Diagnostic(code, DiagnosticSeverity.Error, message, null, null, null, null)
        {
            Location = path is null ? null : new DiagnosticLocation(path, line, null)
        };
    }

    private static bool IsTarget(string key) =>
        key.StartsWith(EditorConfigKeys.Prefix, StringComparison.OrdinalIgnoreCase) ||
        key.Equals(EditorConfigKeys.IndentStyle, StringComparison.OrdinalIgnoreCase) ||
        key.Equals(EditorConfigKeys.IndentSize, StringComparison.OrdinalIgnoreCase) ||
        key.Equals(EditorConfigKeys.TabWidth, StringComparison.OrdinalIgnoreCase);

    private static bool IsUnset(string value) => value.Equals(Unset, StringComparison.OrdinalIgnoreCase);

    private static string[] GetLines(Dictionary<string, string[]> cache, string path)
    {
        if (!cache.TryGetValue(path, out var lines))
        {
            lines = File.ReadAllLines(path);
            cache[path] = lines;
        }

        return lines;
    }

    private static int? FindLine(string[] lines, string key, string value)
    {
        int? result = null;
        for (var i = 0; i < lines.Length; i++)
        {
            var text = lines[i].AsSpan().Trim();
            if (text.IsEmpty || (text[0] is '#' or ';' or '['))
            {
                continue;
            }

            var separator = text.IndexOfAny('=', ':');
            if ((separator > 0) &&
                text[..separator].Trim().Equals(key, StringComparison.OrdinalIgnoreCase) &&
                text[(separator + 1)..].Trim().Equals(value, StringComparison.OrdinalIgnoreCase))
            {
                result = i + 1;
            }
        }

        return result;
    }

    private static string GetName<T>(IEnumerable<(string Name, T Value)> table, T value) =>
        table.First(x => EqualityComparer<T>.Default.Equals(x.Value, value)).Name;

    private static string FormatNumber(int value) => value.ToString(CultureInfo.InvariantCulture);
}
