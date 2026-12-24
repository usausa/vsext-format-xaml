namespace BeaverKnife.FormatXaml.Core.Configuration;

using System.Globalization;
using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;

public static class OptionsResolver
{
    private const string Null = "null";

    private const string EmptyList = "[]";

    private static readonly (string Name, IndentStyle Value)[] IndentStyles =
    [
        ("space", IndentStyle.Space),
        ("tab", IndentStyle.Tab)
    ];

    private static readonly (string Name, TrimBlankLines Value)[] TrimModes =
    [
        ("none", TrimBlankLines.None),
        ("nested", TrimBlankLines.Nested),
        ("all", TrimBlankLines.All)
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

    private static readonly (string Name, RootElementWrap Value)[] RootElementWraps =
    [
        ("default", RootElementWrap.Default),
        ("always", RootElementWrap.Always),
        ("never", RootElementWrap.Never)
    ];

    private static readonly (string Name, CollapseEmptyElements Value)[] CollapseModes =
    [
        ("none", CollapseEmptyElements.None),
        ("empty", CollapseEmptyElements.Empty),
        ("whitespace", CollapseEmptyElements.Whitespace)
    ];

    private static readonly (string Name, MarkupExtensionWrap Value)[] MarkupExtensionWraps =
    [
        ("none", MarkupExtensionWrap.None),
        ("long", MarkupExtensionWrap.LongLines),
        ("always", MarkupExtensionWrap.Always)
    ];

    private static readonly (string Name, EndOfLine Value)[] EndOfLines =
    [
        ("lf", EndOfLine.Lf),
        ("crlf", EndOfLine.CrLf)
    ];

    private static readonly (string Name, FileEncoding Value)[] Encodings =
    [
        ("utf-8", FileEncoding.Utf8),
        ("utf-8-bom", FileEncoding.Utf8Bom),
        ("utf-16le", FileEncoding.Utf16Le),
        ("utf-16be", FileEncoding.Utf16Be)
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
        [ConfigurationKeys.EndOfLine] = [JsonTokenType.String, JsonTokenType.Null],
        [ConfigurationKeys.Encoding] = [JsonTokenType.String, JsonTokenType.Null],
        [ConfigurationKeys.InsertFinalNewline] = [JsonTokenType.True, JsonTokenType.False, JsonTokenType.Null],
        [ConfigurationKeys.IndentElements] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.BreakElements] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.InlineElements] = [JsonTokenType.StartArray],
        [ConfigurationKeys.MaxBlankLines] = [JsonTokenType.Number, JsonTokenType.Null],
        [ConfigurationKeys.TrimBlankLines] = [JsonTokenType.String],
        [ConfigurationKeys.WrapMode] = [JsonTokenType.String],
        [ConfigurationKeys.MaxAttributesOnOneLine] = [JsonTokenType.Number],
        [ConfigurationKeys.MaxAttributesPerLine] = [JsonTokenType.Number, JsonTokenType.Null],
        [ConfigurationKeys.FirstAttributeOnSameLine] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.FillFirstLine] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.AttributeIndent] = [JsonTokenType.String],
        [ConfigurationKeys.MaxLineLength] = [JsonTokenType.Number, JsonTokenType.Null],
        [ConfigurationKeys.WrapLongElements] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.SeparateMarkupExtensions] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.NoWrapElements] = [JsonTokenType.StartArray],
        [ConfigurationKeys.RootElementWrap] = [JsonTokenType.String],
        [ConfigurationKeys.AttributeGroups] = [JsonTokenType.StartArray],
        [ConfigurationKeys.SeparateAttributeGroups] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.SeparateCatchAllAttributes] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.SortAttributes] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.SortAttributesByName] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.FirstLineAttributes] = [JsonTokenType.StartArray],
        [ConfigurationKeys.ClosingBracketOnNewLine] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.SpaceBeforeClosingSlash] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.CollapseEmptyElements] = [JsonTokenType.String],
        [ConfigurationKeys.SortGridChildren] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.SortSetters] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.VisualStatesBeforeContent] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.FormatMarkupExtensions] = [JsonTokenType.True, JsonTokenType.False],
        [ConfigurationKeys.WrapMarkupExtensions] = [JsonTokenType.String],
        [ConfigurationKeys.NoWrapMarkupExtensions] = [JsonTokenType.StartArray],
        [ConfigurationKeys.ThicknessAttributes] = [JsonTokenType.StartArray],
        [ConfigurationKeys.CommentPadding] = [JsonTokenType.Number, JsonTokenType.Null],
        [ConfigurationKeys.IndentComments] = [JsonTokenType.True, JsonTokenType.False]
    };

    private static readonly Dictionary<string, ResolvedValue> Defaults = CreateDefaults();

    public static ResolvedConfiguration Resolve(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        var values = new Dictionary<string, ResolvedValue>(Defaults, StringComparer.Ordinal);
        var diagnostics = new List<Diagnostic>();
        var exclude = new List<GlobPattern>();
        var lists = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        var configurationPath = ConfigurationFileReader.Find(fullPath);
        var keys = configurationPath is null ? [] : ApplyFile(configurationPath, values, exclude, lists, diagnostics);
        var options = CreateOptions(values, lists, keys, diagnostics);
        var resolved = ConfigurationKeys.All.Append(ConfigurationKeys.Exclude).Select(x => values[x]).ToList();
        return new ResolvedConfiguration(diagnostics.Count == 0 ? options : null, resolved, OrderByLine(diagnostics))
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
            (ConfigurationKeys.EndOfLine, Null),
            (ConfigurationKeys.Encoding, Null),
            (ConfigurationKeys.InsertFinalNewline, Null),
            (ConfigurationKeys.IndentElements, GetName(Booleans, options.IndentElements)),
            (ConfigurationKeys.BreakElements, GetName(Booleans, options.BreakElements)),
            (ConfigurationKeys.InlineElements, ConfigurationFileReader.FormatList(options.InlineElements)),
            (ConfigurationKeys.MaxBlankLines, options.MaxBlankLines is { } maxBlankLines ? FormatNumber(maxBlankLines) : Null),
            (ConfigurationKeys.TrimBlankLines, GetName(TrimModes, options.TrimBlankLines)),
            (ConfigurationKeys.WrapMode, GetName(WrapModes, options.WrapMode)),
            (ConfigurationKeys.MaxAttributesOnOneLine, FormatNumber(options.MaxAttributesOnOneLine)),
            (ConfigurationKeys.MaxAttributesPerLine, options.MaxAttributesPerLine is { } perLine ? FormatNumber(perLine) : Null),
            (ConfigurationKeys.FirstAttributeOnSameLine, GetName(Booleans, options.FirstAttributeOnSameLine)),
            (ConfigurationKeys.FillFirstLine, GetName(Booleans, options.FillFirstLine)),
            (ConfigurationKeys.AttributeIndent, GetName(AttributeIndents, options.AttributeIndent)),
            (ConfigurationKeys.MaxLineLength, Null),
            (ConfigurationKeys.WrapLongElements, GetName(Booleans, options.WrapLongElements)),
            (ConfigurationKeys.SeparateMarkupExtensions, GetName(Booleans, options.SeparateMarkupExtensions)),
            (ConfigurationKeys.NoWrapElements, EmptyList),
            (ConfigurationKeys.RootElementWrap, GetName(RootElementWraps, options.RootElementWrap)),
            (ConfigurationKeys.AttributeGroups, EmptyList),
            (ConfigurationKeys.SeparateAttributeGroups, GetName(Booleans, options.SeparateAttributeGroups)),
            (ConfigurationKeys.SeparateCatchAllAttributes, GetName(Booleans, options.SeparateCatchAllAttributes)),
            (ConfigurationKeys.SortAttributes, GetName(Booleans, options.SortAttributes)),
            (ConfigurationKeys.SortAttributesByName, GetName(Booleans, options.SortAttributesByName)),
            (ConfigurationKeys.FirstLineAttributes, EmptyList),
            (ConfigurationKeys.ClosingBracketOnNewLine, GetName(Booleans, options.ClosingBracketOnNewLine)),
            (ConfigurationKeys.SpaceBeforeClosingSlash, GetName(Booleans, options.SpaceBeforeClosingSlash)),
            (ConfigurationKeys.CollapseEmptyElements, GetName(CollapseModes, options.CollapseEmptyElements)),
            (ConfigurationKeys.SortGridChildren, GetName(Booleans, options.SortGridChildren)),
            (ConfigurationKeys.SortSetters, GetName(Booleans, options.SortSetters)),
            (ConfigurationKeys.VisualStatesBeforeContent, GetName(Booleans, options.VisualStatesBeforeContent)),
            (ConfigurationKeys.FormatMarkupExtensions, GetName(Booleans, options.FormatMarkupExtensions)),
            (ConfigurationKeys.WrapMarkupExtensions, GetName(MarkupExtensionWraps, options.WrapMarkupExtensions)),
            (ConfigurationKeys.NoWrapMarkupExtensions, ConfigurationFileReader.FormatList(options.NoWrapMarkupExtensions)),
            (ConfigurationKeys.ThicknessAttributes, EmptyList),
            (ConfigurationKeys.CommentPadding, Null),
            (ConfigurationKeys.IndentComments, GetName(Booleans, options.IndentComments)),
            (ConfigurationKeys.Exclude, EmptyList)
        };

        return defaults.ToDictionary(
            static x => x.Key,
            x => CreateDefaultValue(x.Key, x.Value, options),
            StringComparer.Ordinal);
    }

    private static ResolvedValue CreateDefaultValue(string key, string value, FormatterOptions options)
    {
        var kind = (key == ConfigurationKeys.Exclude) ? OptionValueKind.List : (value == Null) ? OptionValueKind.Null : ToKind(ValueKinds[key][0]);
        return new ResolvedValue(key, value, OptionOrigin.Default, null, null)
        {
            Kind = kind,
            Items = kind == OptionValueKind.List ? GetDefaultItems(key, options) : null
        };
    }

    private static IReadOnlyList<string> GetDefaultItems(string key, FormatterOptions options) => key switch
    {
        ConfigurationKeys.InlineElements => options.InlineElements,
        ConfigurationKeys.NoWrapMarkupExtensions => options.NoWrapMarkupExtensions,
        _ => []
    };

    private static ResolvedValue CreateFileValue(ConfigurationEntry entry, string path) =>
        new(entry.Key, entry.Value, OptionOrigin.File, path, entry.Line)
        {
            Kind = ToKind(entry.Kind),
            Items = entry.Items
        };

    private static OptionValueKind ToKind(JsonTokenType kind) => kind switch
    {
        JsonTokenType.Number => OptionValueKind.Number,
        JsonTokenType.True or JsonTokenType.False => OptionValueKind.Boolean,
        JsonTokenType.Null => OptionValueKind.Null,
        JsonTokenType.StartArray => OptionValueKind.List,
        _ => OptionValueKind.Text
    };

    private static HashSet<string> ApplyFile(string path, Dictionary<string, ResolvedValue> values, List<GlobPattern> exclude, Dictionary<string, IReadOnlyList<string>> lists, List<Diagnostic> diagnostics)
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
                values[entry.Key] = CreateFileValue(entry, path);
                continue;
            }

            if (entry.Key is ConfigurationKeys.NoWrapElements or ConfigurationKeys.InlineElements or ConfigurationKeys.AttributeGroups or ConfigurationKeys.FirstLineAttributes or ConfigurationKeys.NoWrapMarkupExtensions or ConfigurationKeys.ThicknessAttributes)
            {
                if (entry.Items is not { } items)
                {
                    diagnostics.Add(CreateInvalidValue(entry, path));
                }
                else if (ValidateList(entry, items, path, diagnostics))
                {
                    lists[entry.Key] = items;
                    values[entry.Key] = CreateFileValue(entry, path);
                }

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

            values[entry.Key] = CreateFileValue(entry, path);
        }

        return keys;
    }

    private static bool ValidateList(ConfigurationEntry entry, IReadOnlyList<string> items, string path, List<Diagnostic> diagnostics)
    {
        if (entry.Key is ConfigurationKeys.NoWrapElements or ConfigurationKeys.InlineElements or ConfigurationKeys.NoWrapMarkupExtensions)
        {
            if (items.Count > XamlNames.MaxElementNames)
            {
                diagnostics.Add(ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"'{entry.Key}' exceeds {XamlNames.MaxElementNames} items.", path, entry.Line));
                return false;
            }

            var invalid = items.FirstOrDefault(static x => !XamlNames.IsValidElementName(x));
            if (invalid is not null)
            {
                diagnostics.Add(CreateInvalidItem(entry, invalid, path));
                return false;
            }

            return true;
        }

        if (items.Count > AttributeGroupMatcher.MaxGroups)
        {
            diagnostics.Add(ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"'{entry.Key}' exceeds {AttributeGroupMatcher.MaxGroups} items.", path, entry.Line));
            return false;
        }

        if (entry.Key is ConfigurationKeys.FirstLineAttributes or ConfigurationKeys.ThicknessAttributes)
        {
            var pattern = items.FirstOrDefault(static x => !AttributeGroupMatcher.IsSinglePattern(x));
            if (pattern is not null)
            {
                diagnostics.Add(CreateInvalidItem(entry, pattern, path));
                return false;
            }

            return true;
        }

        var patterns = 0;
        foreach (var group in items)
        {
            if (AttributeGroupMatcher.ParseGroup(group) is not { } parsed)
            {
                diagnostics.Add(CreateInvalidItem(entry, group, path));
                return false;
            }

            patterns += parsed.Count;
        }

        if (patterns > AttributeGroupMatcher.MaxPatterns)
        {
            diagnostics.Add(ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"'{entry.Key}' exceeds {AttributeGroupMatcher.MaxPatterns} patterns.", path, entry.Line));
            return false;
        }

        return true;
    }

    private static FormatterOptions CreateOptions(Dictionary<string, ResolvedValue> values, Dictionary<string, IReadOnlyList<string>> lists, HashSet<string> keys, List<Diagnostic> diagnostics)
    {
        bool IsRejected(string key) => keys.Contains(key) && (values[key].Origin == OptionOrigin.Default);

        var defaults = FormatterOptions.Default;

        var indentSizeValue = values[ConfigurationKeys.IndentSize];
        var indentSize = ParseNumber(indentSizeValue, 1, defaults.IndentSize, diagnostics, FormatterOptions.MaxSpaceCount);

        var tabWidthValue = values[ConfigurationKeys.TabWidth];
        if ((tabWidthValue.Origin == OptionOrigin.Default) && (indentSizeValue.Origin != OptionOrigin.Default))
        {
            tabWidthValue = tabWidthValue with { Value = FormatNumber(indentSize) };
            values[ConfigurationKeys.TabWidth] = tabWidthValue;
        }

        var tabWidth = ParseNumber(tabWidthValue, 1, defaults.TabWidth, diagnostics, FormatterOptions.MaxSpaceCount);

        var perLineValue = values[ConfigurationKeys.MaxAttributesPerLine];
        var maxAttributesPerLine = perLineValue.Value == Null
            ? (int?)null
            : ParseNumber(perLineValue, 1, 1, diagnostics);

        var maxLineLengthValue = values[ConfigurationKeys.MaxLineLength];
        var maxLineLength = maxLineLengthValue.Value == Null
            ? (int?)null
            : ParseNumber(maxLineLengthValue, 1, 1, diagnostics);

        var wrapLongValue = values[ConfigurationKeys.WrapLongElements];
        var wrapLong = ParseName(wrapLongValue, Booleans, defaults.WrapLongElements, diagnostics);
        if (wrapLong && (maxLineLength is null) && !IsRejected(ConfigurationKeys.MaxLineLength))
        {
            diagnostics.Add(CreateRequired(ConfigurationKeys.MaxLineLength, wrapLongValue));
        }

        var maxBlankLinesValue = values[ConfigurationKeys.MaxBlankLines];
        var maxBlankLines = maxBlankLinesValue.Value == Null
            ? (int?)null
            : ParseNumber(maxBlankLinesValue, 0, 0, diagnostics);

        var commentPaddingValue = values[ConfigurationKeys.CommentPadding];
        var commentPadding = commentPaddingValue.Value == Null
            ? (int?)null
            : ParseNumber(commentPaddingValue, 0, 0, diagnostics, FormatterOptions.MaxSpaceCount);

        var groups = lists.GetValueOrDefault(ConfigurationKeys.AttributeGroups) ?? [];
        var sortValue = values[ConfigurationKeys.SortAttributes];
        var sort = ParseName(sortValue, Booleans, defaults.SortAttributes, diagnostics);
        if (sort && (groups.Count == 0) && !IsRejected(ConfigurationKeys.AttributeGroups))
        {
            diagnostics.Add(CreateRequired(ConfigurationKeys.AttributeGroups, sortValue));
        }

        var sortSettersValue = values[ConfigurationKeys.SortSetters];
        var sortSetters = ParseName(sortSettersValue, Booleans, defaults.SortSetters, diagnostics);
        if (sortSetters && (groups.Count == 0) && !IsRejected(ConfigurationKeys.AttributeGroups))
        {
            diagnostics.Add(CreateRequired(ConfigurationKeys.AttributeGroups, sortSettersValue));
        }

        var formatMarkupExtensions = ParseName(values[ConfigurationKeys.FormatMarkupExtensions], Booleans, defaults.FormatMarkupExtensions, diagnostics);
        var wrapMarkupExtensionsValue = values[ConfigurationKeys.WrapMarkupExtensions];
        var wrapMarkupExtensions = ParseName(wrapMarkupExtensionsValue, MarkupExtensionWraps, defaults.WrapMarkupExtensions, diagnostics);
        if ((wrapMarkupExtensions != MarkupExtensionWrap.None) && !formatMarkupExtensions && !IsRejected(ConfigurationKeys.FormatMarkupExtensions))
        {
            diagnostics.Add(CreateRequiredTrue(ConfigurationKeys.FormatMarkupExtensions, wrapMarkupExtensionsValue));
        }

        if ((wrapMarkupExtensions == MarkupExtensionWrap.LongLines) && (maxLineLength is null) && !IsRejected(ConfigurationKeys.MaxLineLength))
        {
            diagnostics.Add(CreateRequired(ConfigurationKeys.MaxLineLength, wrapMarkupExtensionsValue));
        }

        return new FormatterOptions
        {
            IndentElements = ParseName(values[ConfigurationKeys.IndentElements], Booleans, defaults.IndentElements, diagnostics),
            BreakElements = ParseName(values[ConfigurationKeys.BreakElements], Booleans, defaults.BreakElements, diagnostics),
            InlineElements = lists.GetValueOrDefault(ConfigurationKeys.InlineElements) ?? defaults.InlineElements,
            MaxBlankLines = maxBlankLines,
            TrimBlankLines = ParseName(values[ConfigurationKeys.TrimBlankLines], TrimModes, defaults.TrimBlankLines, diagnostics),
            WrapMode = ParseName(values[ConfigurationKeys.WrapMode], WrapModes, defaults.WrapMode, diagnostics),
            MaxAttributesOnOneLine = ParseNumber(values[ConfigurationKeys.MaxAttributesOnOneLine], 0, defaults.MaxAttributesOnOneLine, diagnostics),
            MaxAttributesPerLine = maxAttributesPerLine,
            FirstAttributeOnSameLine = ParseName(values[ConfigurationKeys.FirstAttributeOnSameLine], Booleans, defaults.FirstAttributeOnSameLine, diagnostics),
            FillFirstLine = ParseName(values[ConfigurationKeys.FillFirstLine], Booleans, defaults.FillFirstLine, diagnostics),
            FirstLineAttributes = lists.GetValueOrDefault(ConfigurationKeys.FirstLineAttributes) ?? [],
            AttributeIndent = ParseName(values[ConfigurationKeys.AttributeIndent], AttributeIndents, defaults.AttributeIndent, diagnostics),
            NoWrapElements = lists.GetValueOrDefault(ConfigurationKeys.NoWrapElements) ?? [],
            RootElementWrap = ParseName(values[ConfigurationKeys.RootElementWrap], RootElementWraps, defaults.RootElementWrap, diagnostics),
            SeparateMarkupExtensions = ParseName(values[ConfigurationKeys.SeparateMarkupExtensions], Booleans, defaults.SeparateMarkupExtensions, diagnostics),
            SeparateAttributeGroups = ParseName(values[ConfigurationKeys.SeparateAttributeGroups], Booleans, defaults.SeparateAttributeGroups, diagnostics),
            SeparateCatchAllAttributes = ParseName(values[ConfigurationKeys.SeparateCatchAllAttributes], Booleans, defaults.SeparateCatchAllAttributes, diagnostics),
            AttributeGroups = groups,
            SortAttributes = sort,
            SortAttributesByName = ParseName(values[ConfigurationKeys.SortAttributesByName], Booleans, defaults.SortAttributesByName, diagnostics),
            MaxLineLength = maxLineLength,
            WrapLongElements = wrapLong,
            ClosingBracketOnNewLine = ParseName(values[ConfigurationKeys.ClosingBracketOnNewLine], Booleans, defaults.ClosingBracketOnNewLine, diagnostics),
            SpaceBeforeClosingSlash = ParseName(values[ConfigurationKeys.SpaceBeforeClosingSlash], Booleans, defaults.SpaceBeforeClosingSlash, diagnostics),
            CollapseEmptyElements = ParseName(values[ConfigurationKeys.CollapseEmptyElements], CollapseModes, defaults.CollapseEmptyElements, diagnostics),
            SortGridChildren = ParseName(values[ConfigurationKeys.SortGridChildren], Booleans, defaults.SortGridChildren, diagnostics),
            SortSetters = sortSetters,
            VisualStatesBeforeContent = ParseName(values[ConfigurationKeys.VisualStatesBeforeContent], Booleans, defaults.VisualStatesBeforeContent, diagnostics),
            FormatMarkupExtensions = formatMarkupExtensions,
            WrapMarkupExtensions = wrapMarkupExtensions,
            NoWrapMarkupExtensions = lists.GetValueOrDefault(ConfigurationKeys.NoWrapMarkupExtensions) ?? defaults.NoWrapMarkupExtensions,
            ThicknessAttributes = lists.GetValueOrDefault(ConfigurationKeys.ThicknessAttributes) ?? [],
            CommentPadding = commentPadding,
            IndentComments = ParseName(values[ConfigurationKeys.IndentComments], Booleans, defaults.IndentComments, diagnostics),
            EndOfLine = ParseNullableName(values[ConfigurationKeys.EndOfLine], EndOfLines, diagnostics),
            Encoding = ParseNullableName(values[ConfigurationKeys.Encoding], Encodings, diagnostics),
            InsertFinalNewline = ParseNullableName(values[ConfigurationKeys.InsertFinalNewline], Booleans, diagnostics),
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

    private static List<Diagnostic> OrderByLine(List<Diagnostic> diagnostics) =>
        diagnostics.Count > 1 ? diagnostics.OrderBy(static x => x.Location?.Line ?? 0).ToList() : diagnostics;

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

    private static T? ParseNullableName<T>(ResolvedValue value, IEnumerable<(string Name, T Value)> table, List<Diagnostic> diagnostics)
        where T : struct =>
        value.Kind == OptionValueKind.Null ? null : ParseName(value, table, default(T), diagnostics);

    private static int ParseNumber(ResolvedValue value, int minimum, int fallback, List<Diagnostic> diagnostics, int maximum = Int32.MaxValue)
    {
        if (Int32.TryParse(value.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && (number >= minimum) && (number <= maximum))
        {
            return number;
        }

        diagnostics.Add(CreateInvalidValue(value));
        return fallback;
    }

    private static Diagnostic CreateInvalidValue(ResolvedValue value) =>
        ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"Invalid value '{value.Value}' for '{value.Key}'.", value.Path, value.Line);

    private static Diagnostic CreateRequired(string key, ResolvedValue value) =>
        ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"'{key}' is required when '{value.Key}' is {FormatValue(value)}.", value.Path, value.Line);

    private static Diagnostic CreateRequiredTrue(string key, ResolvedValue value) =>
        ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"'{key}' must be true when '{value.Key}' is {FormatValue(value)}.", value.Path, value.Line);

    private static string FormatValue(ResolvedValue value) =>
        value.Kind == OptionValueKind.Text ? $"'{value.Value}'" : value.Value;

    private static Diagnostic CreateInvalidItem(ConfigurationEntry entry, string item, string path) =>
        ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"Invalid value '{item}' for '{entry.Key}'.", path, entry.Line);

    private static Diagnostic CreateInvalidValue(ConfigurationEntry entry, string path) =>
        ConfigurationFileReader.CreateError(DiagnosticCodes.InvalidConfiguration, $"Invalid value '{entry.Value}' for '{entry.Key}'.", path, entry.Line);

    private static string GetName<T>(IEnumerable<(string Name, T Value)> table, T value) =>
        table.First(x => EqualityComparer<T>.Default.Equals(x.Value, value)).Name;

    private static string FormatNumber(int value) => value.ToString(CultureInfo.InvariantCulture);
}
