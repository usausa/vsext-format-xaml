namespace BeaverKnife.FormatXaml.Core.Configuration;

using System.Globalization;
using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public static class OptionsResolver
{
    private const string Null = "null";

    private const string EmptyList = "[]";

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

    private static readonly (string Name, AttributeIndent Value)[] AttributeIndents =
    [
        ("align", AttributeIndent.Align),
        ("indent", AttributeIndent.Indent)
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

    private static readonly Dictionary<string, JsonTokenType[]> ValueKinds = new(StringComparer.Ordinal)
    {
        [ConfigurationKeys.IndentStyle] = [JsonTokenType.String],
        [ConfigurationKeys.IndentSize] = [JsonTokenType.Number],
        [ConfigurationKeys.TabWidth] = [JsonTokenType.Number],
        [ConfigurationKeys.WrapMode] = [JsonTokenType.String],
        [ConfigurationKeys.MaxAttributesOnOneLine] = [JsonTokenType.Number],
        [ConfigurationKeys.MaxAttributesPerLine] = [JsonTokenType.Number, JsonTokenType.Null],
        [ConfigurationKeys.FirstAttributeOnSameLine] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.AttributeIndent] = [JsonTokenType.String],
        [ConfigurationKeys.Dialect] = [JsonTokenType.String]
    };

    private static readonly Dictionary<string, ResolvedValue> Defaults = CreateDefaults();

    public static ResolvedConfiguration Resolve(string filePath, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var fullPath = Path.GetFullPath(filePath);
        var values = new Dictionary<string, ResolvedValue>(Defaults, StringComparer.Ordinal);
        var diagnostics = new List<Diagnostic>();
        var exclude = new List<GlobPattern>();

        var configurationPath = ConfigurationFileReader.Find(fullPath);
        if (configurationPath is not null)
        {
            ApplyFile(configurationPath, values, exclude, diagnostics);
        }

        if (overrides is not null)
        {
            ApplyOverrides(overrides, values, diagnostics);
        }

        var options = CreateOptions(values, diagnostics);
        var resolved = ConfigurationKeys.All.Append(ConfigurationKeys.Exclude).Select(x => values[x]).ToList();
        return new ResolvedConfiguration(diagnostics.Count == 0 ? options : null, resolved, diagnostics)
        {
            ConfigurationPath = configurationPath,
            Exclude = exclude.Select(static x => x.Pattern).ToList(),
            IsExcluded = (configurationPath is not null) && IsExcluded(configurationPath, fullPath, exclude)
        };
    }

    private static Dictionary<string, ResolvedValue> CreateDefaults()
    {
        var options = FormatterOptions.Default;
        var defaults = new (string Key, string Value)[]
        {
            (ConfigurationKeys.IndentStyle, GetName(IndentStyles, options.IndentStyle)),
            (ConfigurationKeys.IndentSize, FormatNumber(options.IndentSize)),
            (ConfigurationKeys.TabWidth, FormatNumber(options.TabWidth)),
            (ConfigurationKeys.WrapMode, GetName(WrapModes, options.WrapMode)),
            (ConfigurationKeys.MaxAttributesOnOneLine, FormatNumber(options.MaxAttributesOnOneLine)),
            (ConfigurationKeys.MaxAttributesPerLine, options.MaxAttributesPerLine is { } perLine ? FormatNumber(perLine) : Null),
            (ConfigurationKeys.FirstAttributeOnSameLine, GetName(Booleans, options.FirstAttributeOnSameLine)),
            (ConfigurationKeys.AttributeIndent, GetName(AttributeIndents, options.AttributeIndent)),
            (ConfigurationKeys.Dialect, GetName(Dialects, options.Dialect)),
            (ConfigurationKeys.Exclude, EmptyList)
        };

        return defaults.ToDictionary(
            static x => x.Key,
            static x => new ResolvedValue(x.Key, x.Value, OptionOrigin.Default, null, null),
            StringComparer.Ordinal);
    }

    private static void ApplyFile(string path, Dictionary<string, ResolvedValue> values, List<GlobPattern> exclude, List<Diagnostic> diagnostics)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in ConfigurationFileReader.Read(path, diagnostics))
        {
            if (!keys.Add(entry.Key))
            {
                diagnostics.Add(ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"Duplicate key '{entry.Key}'.", path, entry.Line));
                continue;
            }

            if (entry.Key == ConfigurationKeys.Schema)
            {
                if (entry.Kind != JsonTokenType.String)
                {
                    diagnostics.Add(CreateInvalidValue(entry, path));
                }

                continue;
            }

            if (entry.Key == ConfigurationKeys.Exclude)
            {
                if ((entry.Items is not { } items) || items.Any(String.IsNullOrWhiteSpace))
                {
                    diagnostics.Add(CreateInvalidValue(entry, path));
                    continue;
                }

                exclude.AddRange(items.Select(static x => new GlobPattern(x)));
                values[entry.Key] = new ResolvedValue(entry.Key, entry.Value, OptionOrigin.File, path, entry.Line);
                continue;
            }

            if (!ValueKinds.TryGetValue(entry.Key, out var kinds))
            {
                diagnostics.Add(ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"Unknown key '{entry.Key}'.", path, entry.Line));
                continue;
            }

            if (!kinds.Contains(entry.Kind))
            {
                diagnostics.Add(CreateInvalidValue(entry, path));
                continue;
            }

            values[entry.Key] = new ResolvedValue(entry.Key, entry.Value, OptionOrigin.File, path, entry.Line);
        }
    }

    private static void ApplyOverrides(IReadOnlyDictionary<string, string> overrides, Dictionary<string, ResolvedValue> values, List<Diagnostic> diagnostics)
    {
        foreach (var (key, value) in overrides.OrderBy(static x => x.Key, StringComparer.Ordinal))
        {
            if (!ValueKinds.ContainsKey(key))
            {
                diagnostics.Add(ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidArgument, $"Unknown key '{key}'.", null, null));
                continue;
            }

            values[key] = new ResolvedValue(key, value, OptionOrigin.Explicit, null, null);
        }
    }

    private static FormatterOptions CreateOptions(Dictionary<string, ResolvedValue> values, List<Diagnostic> diagnostics)
    {
        var defaults = FormatterOptions.Default;

        var indentSizeValue = values[ConfigurationKeys.IndentSize];
        var indentSize = ParseNumber(indentSizeValue, 1, defaults.IndentSize, diagnostics);

        var tabWidthValue = values[ConfigurationKeys.TabWidth];
        var tabWidth = (tabWidthValue.Origin == OptionOrigin.Default) && (indentSizeValue.Origin != OptionOrigin.Default)
            ? indentSize
            : ParseNumber(tabWidthValue, 1, defaults.TabWidth, diagnostics);

        var perLineValue = values[ConfigurationKeys.MaxAttributesPerLine];
        var maxAttributesPerLine = perLineValue.Value == Null
            ? (int?)null
            : ParseNumber(perLineValue, 1, 1, diagnostics);

        return new FormatterOptions
        {
            Dialect = ParseName(values[ConfigurationKeys.Dialect], Dialects, defaults.Dialect, diagnostics),
            WrapMode = ParseName(values[ConfigurationKeys.WrapMode], WrapModes, defaults.WrapMode, diagnostics),
            MaxAttributesOnOneLine = ParseNumber(values[ConfigurationKeys.MaxAttributesOnOneLine], 0, defaults.MaxAttributesOnOneLine, diagnostics),
            MaxAttributesPerLine = maxAttributesPerLine,
            FirstAttributeOnSameLine = ParseName(values[ConfigurationKeys.FirstAttributeOnSameLine], Booleans, defaults.FirstAttributeOnSameLine, diagnostics),
            AttributeIndent = ParseName(values[ConfigurationKeys.AttributeIndent], AttributeIndents, defaults.AttributeIndent, diagnostics),
            IndentStyle = ParseName(values[ConfigurationKeys.IndentStyle], IndentStyles, defaults.IndentStyle, diagnostics),
            IndentSize = indentSize,
            TabWidth = tabWidth
        };
    }

    private static bool IsExcluded(string configurationPath, string filePath, List<GlobPattern> exclude)
    {
        if (exclude.Count == 0)
        {
            return false;
        }

        var relativePath = Path.GetRelativePath(Path.GetDirectoryName(configurationPath)!, filePath);
        return exclude.Any(x => x.IsMatch(relativePath));
    }

    private static T ParseName<T>(ResolvedValue value, IEnumerable<(string Name, T Value)> table, T fallback, List<Diagnostic> diagnostics)
    {
        foreach (var (name, result) in table)
        {
            if (name.Equals(value.Value, StringComparison.Ordinal))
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
        return ConfigurationFileReader.CreateError(code, $"Invalid value '{value.Value}' for '{value.Key}'.", value.Path, value.Line);
    }

    private static Diagnostic CreateInvalidValue(ConfigurationEntry entry, string path) =>
        ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"Invalid value '{entry.Value}' for '{entry.Key}'.", path, entry.Line);

    private static string GetName<T>(IEnumerable<(string Name, T Value)> table, T value) =>
        table.First(x => EqualityComparer<T>.Default.Equals(x.Value, value)).Name;

    private static string FormatNumber(int value) => value.ToString(CultureInfo.InvariantCulture);
}
