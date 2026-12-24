namespace BeaverKnife.FormatXaml.Tools.Migration;

using System.Globalization;
using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;

internal static class XamlStylerMigrator
{
    private const string IndentSize = "IndentSize";
    private const string IndentWithTabs = "IndentWithTabs";
    private const string AttributesTolerance = "AttributesTolerance";
    private const string KeepFirstAttributeOnSameLine = "KeepFirstAttributeOnSameLine";
    private const string MaxAttributeCharactersPerLine = "MaxAttributeCharactersPerLine";
    private const string MaxAttributesPerLine = "MaxAttributesPerLine";
    private const string NewlineExemptionElements = "NewlineExemptionElements";
    private const string SeparateByGroups = "SeparateByGroups";
    private const string AttributeIndentation = "AttributeIndentation";
    private const string AttributeIndentationStyle = "AttributeIndentationStyle";
    private const string RemoveDesignTimeReferences = "RemoveDesignTimeReferences";
    private const string EnableAttributeReordering = "EnableAttributeReordering";
    private const string AttributeOrderingRuleGroups = "AttributeOrderingRuleGroups";
    private const string FirstLineAttributes = "FirstLineAttributes";
    private const string OrderAttributesByName = "OrderAttributesByName";
    private const string PutEndingBracketOnNewLine = "PutEndingBracketOnNewLine";
    private const string RemoveEndingTagOfEmptyElement = "RemoveEndingTagOfEmptyElement";
    private const string SpaceBeforeClosingSlash = "SpaceBeforeClosingSlash";
    private const string RootElementLineBreakRule = "RootElementLineBreakRule";
    private const string ReorderVsm = "ReorderVSM";
    private const string ReorderGridChildren = "ReorderGridChildren";
    private const string ReorderCanvasChildren = "ReorderCanvasChildren";
    private const string ReorderSetters = "ReorderSetters";
    private const string FormatMarkupExtension = "FormatMarkupExtension";
    private const string NoNewLineMarkupExtensions = "NoNewLineMarkupExtensions";
    private const string ThicknessSeparator = "ThicknessSeparator";
    private const string ThicknessAttributes = "ThicknessAttributes";
    private const string FormatOnSave = "FormatOnSave";
    private const string SaveAndCloseOnFormat = "SaveAndCloseOnFormat";
    private const string CommentPadding = "CommentPadding";
    private const string IgnoreDesignTimeReferencePrefix = "IgnoreDesignTimeReferencePrefix";
    private const string SuppressProcessing = "SuppressProcessing";
    private const string ElementLayout = "(element layout)";

    private const string SameBehavior = "Same as this tool.";
    private const string VisualStudioSetting = "Uses the Visual Studio setting.";
    private const string NoGroups = "There are no attribute groups.";
    private const string ValuesNotParsed = "Values that cannot be parsed are not changed.";

    private const string BindExtension = "x:Bind";
    private const int CommaSeparator = 2;
    private const int LastPosition = 2;

    private static readonly string[] RootElementWraps = ["default", "always", "never"];

    private static readonly Setting[] Settings =
    [
        new(IndentSize, SettingKind.Integer, -1),
        new(IndentWithTabs, SettingKind.NullableBoolean, null),
        new(AttributesTolerance, SettingKind.Integer, 2),
        new(KeepFirstAttributeOnSameLine, SettingKind.Boolean, false),
        new(MaxAttributeCharactersPerLine, SettingKind.Integer, 0),
        new(MaxAttributesPerLine, SettingKind.Integer, 1),
        new(NewlineExemptionElements, SettingKind.Text, "RadialGradientBrush, GradientStop, LinearGradientBrush, ScaleTransform, SkewTransform, RotateTransform, TranslateTransform, Trigger, Condition, Setter"),
        new(SeparateByGroups, SettingKind.Boolean, false),
        new(AttributeIndentation, SettingKind.Integer, 0),
        new(AttributeIndentationStyle, SettingKind.Enumeration, 1, ["Mixed", "Spaces"]),
        new(RemoveDesignTimeReferences, SettingKind.Boolean, false),
        new(EnableAttributeReordering, SettingKind.Boolean, true),
        new(AttributeOrderingRuleGroups, SettingKind.TextArray, new[]
        {
            "x:Class",
            "xmlns, xmlns:x",
            "xmlns:*",
            "x:Key, Key, x:Name, Name, x:Uid, Uid, Title",
            "Grid.Row, Grid.RowSpan, Grid.Column, Grid.ColumnSpan, Canvas.Left, Canvas.Top, Canvas.Right, Canvas.Bottom",
            "Width, Height, MinWidth, MinHeight, MaxWidth, MaxHeight",
            "Margin, Padding, HorizontalAlignment, VerticalAlignment, HorizontalContentAlignment, VerticalContentAlignment, Panel.ZIndex",
            "*:*, *",
            "PageSource, PageIndex, Offset, Color, TargetName, Property, Value, StartPoint, EndPoint",
            "mc:Ignorable, d:IsDataSource, d:LayoutOverrides, d:IsStaticText",
            "Storyboard.*, From, To, Duration"
        }),
        new(FirstLineAttributes, SettingKind.Text, string.Empty),
        new(OrderAttributesByName, SettingKind.Boolean, true),
        new(PutEndingBracketOnNewLine, SettingKind.Boolean, false),
        new(RemoveEndingTagOfEmptyElement, SettingKind.Boolean, true),
        new(SpaceBeforeClosingSlash, SettingKind.Boolean, true),
        new(RootElementLineBreakRule, SettingKind.Enumeration, 0, ["Default", "Always", "Never"]),
        new(ReorderVsm, SettingKind.Enumeration, 2, ["None", "First", "Last"]),
        new(ReorderGridChildren, SettingKind.Boolean, false),
        new(ReorderCanvasChildren, SettingKind.Boolean, false),
        new(ReorderSetters, SettingKind.Enumeration, 0, ["None", "Property", "TargetName", "TargetNameThenProperty"]),
        new(FormatMarkupExtension, SettingKind.Boolean, true),
        new(NoNewLineMarkupExtensions, SettingKind.Text, "x:Bind, Binding"),
        new(ThicknessSeparator, SettingKind.Enumeration, 2, ["None", "Space", "Comma"]),
        new(ThicknessAttributes, SettingKind.Text, "Margin, Padding, BorderThickness, ThumbnailClipMargin"),
        new(FormatOnSave, SettingKind.Boolean, true),
        new(SaveAndCloseOnFormat, SettingKind.Boolean, true),
        new(CommentPadding, SettingKind.Integer, 2),
        new(IgnoreDesignTimeReferencePrefix, SettingKind.Boolean, false),
        new(SuppressProcessing, SettingKind.Boolean, false)
    ];

    private enum SettingKind
    {
        Integer,
        Boolean,
        NullableBoolean,
        Text,
        TextArray,
        Enumeration
    }

    public static MigrationResult Migrate(IReadOnlyList<XamlStylerEntry> entries, string displayPath)
    {
        var diagnostics = new List<Diagnostic>();
        var values = Settings.ToDictionary(static x => x.Name, static x => new SettingValue(x, x.Default, null, false), StringComparer.Ordinal);
        var unknown = new List<MigrationItem>();
        var lines = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (!lines.TryAdd(entry.Key, entry.Line))
            {
                diagnostics.Add(XamlStylerReader.CreateError(DiagnosticCodes.InvalidConfiguration, String.Format(CultureInfo.InvariantCulture, "Duplicate key '{0}' (line {1}).", entry.Key, lines[entry.Key]), displayPath, entry.Line));
                continue;
            }

            var setting = Array.Find(Settings, x => x.Name.Equals(entry.Key, StringComparison.OrdinalIgnoreCase));
            if (setting is null)
            {
                unknown.Add(new MigrationItem(entry.Key, entry.Value.GetRawText(), entry.Line, MigrationStatus.Unknown, null, "Not a XAML Styler setting."));
                continue;
            }

            if (!TryParse(setting, entry.Value, out var value))
            {
                diagnostics.Add(XamlStylerReader.CreateError(DiagnosticCodes.InvalidConfiguration, String.Format(CultureInfo.InvariantCulture, "Invalid value for '{0}'.", setting.Name), displayPath, entry.Line));
                continue;
            }

            values[setting.Name] = new SettingValue(setting, value, entry.Line, entry.HasRawControlCharacter);
        }

        var context = new Context(values);
        var groups = ConvertGroups((string[])values[AttributeOrderingRuleGroups].Value!);
        var exceeded = (groups.Groups.Count > AttributeGroupMatcher.MaxGroups) || (groups.Groups.Sum(static x => x.Split(',').Length) > AttributeGroupMatcher.MaxPatterns);
        if (exceeded)
        {
            diagnostics.Add(XamlStylerReader.CreateError(DiagnosticCodes.LimitExceeded, String.Format(CultureInfo.InvariantCulture, "'{0}' exceeds the limits of '{1}'.", AttributeOrderingRuleGroups, ConfigurationKeys.AttributeGroups), displayPath, values[AttributeOrderingRuleGroups].Line));
        }

        ConvertLayout(context);
        ConvertGroupSettings(context, groups);
        ConvertFirstLineAttributes(context, exceeded ? null : AttributeGroupMatcher.Create(groups.Groups));
        ConvertChildren(context, groups.Groups.Count > 0);
        ConvertOthers(context);
        context.Items.Sort(static (x, y) => GetIndex(x.Key).CompareTo(GetIndex(y.Key)));
        context.AddBehavior(
            ElementLayout,
            "always",
            MigrationStatus.Approximate,
            "XAML Styler also changes the whitespace in text and aligns the lines of multi-line comments.",
            (ConfigurationKeys.IndentElements, true),
            (ConfigurationKeys.BreakElements, true),
            (ConfigurationKeys.MaxBlankLines, null),
            (ConfigurationKeys.IndentComments, true));
        context.Items.AddRange(unknown);

        if (diagnostics.Count > 0)
        {
            return new MigrationResult(context.Items, null, diagnostics.OrderBy(static x => x.Location?.Line ?? 0).ToList());
        }

        var configuration = ConfigurationKeys.All
            .Where(context.Configuration.ContainsKey)
            .Select(x => new KeyValuePair<string, object?>(x, context.Configuration[x]))
            .ToList();
        return new MigrationResult(context.Items, configuration, diagnostics);
    }

    private static void ConvertLayout(Context context)
    {
        var indentSize = (int)context[IndentSize].Value!;
        if (indentSize > 0)
        {
            context.Add(IndentSize, MigrationStatus.Converted, null, (ConfigurationKeys.IndentSize, Math.Min(indentSize, FormatterOptions.MaxSpaceCount)));
        }
        else
        {
            context.Add(IndentSize, MigrationStatus.Ignored, VisualStudioSetting);
        }

        var tabs = (bool?)context[IndentWithTabs].Value;
        if (tabs is { } useTabs)
        {
            context.Add(IndentWithTabs, MigrationStatus.Converted, null, (ConfigurationKeys.IndentStyle, useTabs ? "tab" : "space"));
        }
        else
        {
            context.Add(IndentWithTabs, MigrationStatus.Ignored, VisualStudioSetting);
        }

        context.Add(AttributesTolerance, MigrationStatus.Converted, null, (ConfigurationKeys.MaxAttributesOnOneLine, Math.Max(0, (int)context[AttributesTolerance].Value!)));

        var keepFirst = (bool)context[KeepFirstAttributeOnSameLine].Value!;
        context.Add(KeepFirstAttributeOnSameLine, MigrationStatus.Converted, null, (ConfigurationKeys.FirstAttributeOnSameLine, keepFirst), (ConfigurationKeys.FillFirstLine, keepFirst));

        var maxCharacters = (int)context[MaxAttributeCharactersPerLine].Value!;
        if (maxCharacters > 0)
        {
            context.Add(MaxAttributeCharactersPerLine, MigrationStatus.Approximate, "The line length includes the indentation.", (ConfigurationKeys.MaxLineLength, maxCharacters));
        }
        else
        {
            context.Add(MaxAttributeCharactersPerLine, MigrationStatus.Converted, null, (ConfigurationKeys.MaxLineLength, null));
        }

        var perLine = (int)context[MaxAttributesPerLine].Value!;
        context.Add(MaxAttributesPerLine, MigrationStatus.Converted, null, (ConfigurationKeys.MaxAttributesPerLine, perLine < 1 ? null : perLine), (ConfigurationKeys.SeparateCatchAllAttributes, false));

        var names = SplitList((string)context[NewlineExemptionElements].Value!);
        var valid = names.Where(XamlNames.IsValidElementName).Distinct(StringComparer.Ordinal).Take(XamlNames.MaxElementNames).ToList();
        var skipped = names.Where(x => !XamlNames.IsValidElementName(x)).ToList();
        context.Add(
            NewlineExemptionElements,
            skipped.Count == 0 ? MigrationStatus.Converted : MigrationStatus.Approximate,
            skipped.Count == 0 ? null : "Invalid names were skipped: " + String.Join(", ", skipped) + ".",
            (ConfigurationKeys.NoWrapElements, valid));

        var rootRule = (int)context[RootElementLineBreakRule].Value!;
        var eachLine = (rootRule == 1) && (perLine != 1);
        context.Add(
            RootElementLineBreakRule,
            eachLine ? MigrationStatus.Approximate : MigrationStatus.Converted,
            eachLine ? "XAML Styler puts each attribute of the root element on its own line." : null,
            (ConfigurationKeys.RootElementWrap, RootElementWraps[rootRule]));

        var indentation = (int)context[AttributeIndentation].Value!;
        if (indentation <= 0)
        {
            context.Add(AttributeIndentation, MigrationStatus.Converted, null, (ConfigurationKeys.AttributeIndent, keepFirst ? "align" : "indent"));
        }
        else if ((indentation == (indentSize > 0 ? indentSize : 4)) && (tabs != true))
        {
            context.Add(AttributeIndentation, MigrationStatus.Converted, null, (ConfigurationKeys.AttributeIndent, "indent"));
        }
        else
        {
            context.Add(AttributeIndentation, MigrationStatus.Approximate, String.Format(CultureInfo.InvariantCulture, "Indented by one indent level instead of {0} spaces.", indentation), (ConfigurationKeys.AttributeIndent, "indent"));
        }

        if (tabs != true)
        {
            context.Add(AttributeIndentationStyle, MigrationStatus.Ignored, "Only used with tab indentation.");
        }
        else if ((int)context[AttributeIndentationStyle].Value! == 1)
        {
            context.Add(AttributeIndentationStyle, MigrationStatus.Converted, SameBehavior);
        }
        else
        {
            context.Add(AttributeIndentationStyle, MigrationStatus.Approximate, "The aligned part is filled with spaces, and tabs in the element line are kept.");
        }

        var bracket = (bool)context[PutEndingBracketOnNewLine].Value!;
        context.Add(
            PutEndingBracketOnNewLine,
            bracket ? MigrationStatus.Approximate : MigrationStatus.Converted,
            bracket ? "The bracket is placed at the indentation of the element line." : null,
            (ConfigurationKeys.ClosingBracketOnNewLine, bracket));

        context.Add(SpaceBeforeClosingSlash, MigrationStatus.Converted, null, (ConfigurationKeys.SpaceBeforeClosingSlash, (bool)context[SpaceBeforeClosingSlash].Value!));
        context.Add(RemoveEndingTagOfEmptyElement, MigrationStatus.Converted, null, (ConfigurationKeys.CollapseEmptyElements, (bool)context[RemoveEndingTagOfEmptyElement].Value! ? "whitespace" : "none"));
    }

    private static void ConvertGroupSettings(Context context, GroupConversion groups)
    {
        var hasGroups = groups.Groups.Count > 0;
        var message = GetMessage(groups);
        context.Add(
            AttributeOrderingRuleGroups,
            message is null ? MigrationStatus.Converted : MigrationStatus.Approximate,
            message,
            (ConfigurationKeys.AttributeGroups, groups.Groups));

        context.Add(SeparateByGroups, MigrationStatus.Converted, null, (ConfigurationKeys.SeparateAttributeGroups, (bool)context[SeparateByGroups].Value!));
        AddRequiringGroups(context, EnableAttributeReordering, ConfigurationKeys.SortAttributes, hasGroups);
        context.Add(OrderAttributesByName, MigrationStatus.Converted, null, (ConfigurationKeys.SortAttributesByName, (bool)context[OrderAttributesByName].Value!));
    }

    private static void AddRequiringGroups(Context context, string name, string key, bool hasGroups)
    {
        var value = (bool)context[name].Value!;
        if (value && !hasGroups)
        {
            context.Add(name, MigrationStatus.Approximate, NoGroups, (key, false));
        }
        else
        {
            context.Add(name, MigrationStatus.Converted, null, (key, value));
        }
    }

    private static void ConvertFirstLineAttributes(Context context, AttributeGroupMatcher? groups)
    {
        var names = SplitList((string)context[FirstLineAttributes].Value!);
        if (names.Count == 0)
        {
            context.Add(FirstLineAttributes, MigrationStatus.Ignored, SameBehavior);
            return;
        }

        if (!(bool)context[EnableAttributeReordering].Value!)
        {
            context.Add(FirstLineAttributes, MigrationStatus.Ignored, "Only used with EnableAttributeReordering.");
            return;
        }

        var byName = (bool)context[OrderAttributesByName].Value!;
        var valid = names
            .Where(IsAttributeName)
            .Distinct(StringComparer.Ordinal)
            .Take(AttributeGroupMatcher.MaxGroups)
            .Select(x => (Name: x, Rank: groups?.GetRank(x) ?? default))
            .OrderBy(static x => x.Rank.Group)
            .ThenBy(static x => x.Rank.Priority)
            .ThenBy(x => byName ? x.Name : string.Empty, StringComparer.Ordinal)
            .Select(static x => x.Name)
            .ToList();
        var skipped = names.Where(static x => !IsAttributeName(x)).ToList();
        var message = "Attributes are also moved to the front in elements that are not wrapped.";
        if (skipped.Count > 0)
        {
            message += " Invalid names were skipped: " + String.Join(", ", skipped) + ".";
        }

        context.Add(FirstLineAttributes, MigrationStatus.Approximate, message, (ConfigurationKeys.FirstLineAttributes, valid));
    }

    private static bool IsAttributeName(string name) =>
        AttributeGroupMatcher.IsSinglePattern(name) && !name.AsSpan().ContainsAny('*', '?');

    private static void ConvertChildren(Context context, bool hasGroups)
    {
        var position = (int)context[ReorderVsm].Value!;
        if (position == LastPosition)
        {
            context.Add(ReorderVsm, MigrationStatus.Unsupported, "Visual states are not moved after the content.");
        }
        else
        {
            context.Add(
                ReorderVsm,
                position == 0 ? MigrationStatus.Converted : MigrationStatus.Approximate,
                position == 0 ? null : "Visual states are put after all property elements before the content, and the other elements are not moved.",
                (ConfigurationKeys.VisualStatesBeforeContent, position != 0));
        }

        var sortGridChildren = (bool)context[ReorderGridChildren].Value!;
        context.Add(
            ReorderGridChildren,
            sortGridChildren ? MigrationStatus.Approximate : MigrationStatus.Converted,
            sortGridChildren ? "Overlapping elements, and elements that share a row or column with a spanning element, keep their order." : null,
            (ConfigurationKeys.SortGridChildren, sortGridChildren));

        var sortSetters = (int)context[ReorderSetters].Value! != 0;
        if (sortSetters && !hasGroups)
        {
            context.Add(ReorderSetters, MigrationStatus.Approximate, NoGroups, (ConfigurationKeys.SortSetters, false));
        }
        else
        {
            context.Add(
                ReorderSetters,
                sortSetters ? MigrationStatus.Approximate : MigrationStatus.Converted,
                sortSetters ? "Setters are sorted in the order of attributeGroups, not by name or TargetName." : null,
                (ConfigurationKeys.SortSetters, sortSetters));
        }
    }

    private static void ConvertOthers(Context context)
    {
        AddUnsupportedIf(context, RemoveDesignTimeReferences, "Design-time references are not removed.");
        AddUnsupportedIf(context, ReorderCanvasChildren, "Child elements of Canvas are not reordered.");
        ConvertMarkupExtensions(context);
        ConvertThickness(context);
        context.Add(CommentPadding, MigrationStatus.Approximate, "The padding of multi-line comments and #region comments is not changed.", (ConfigurationKeys.CommentPadding, Math.Clamp((int)context[CommentPadding].Value!, 0, FormatterOptions.MaxSpaceCount)));
        context.Add(FormatOnSave, MigrationStatus.Ignored, "Set 'Format on save' in the Visual Studio extension.");
        context.Add(SaveAndCloseOnFormat, MigrationStatus.Ignored, "Not used by this tool.");
        AddUnsupportedIf(context, IgnoreDesignTimeReferencePrefix, "Prefixes are not ignored when matching attribute groups.");
        AddUnsupportedIf(context, SuppressProcessing, "Use 'exclude' to skip files.");
    }

    private static void ConvertMarkupExtensions(Context context)
    {
        var format = (bool)context[FormatMarkupExtension].Value!;
        context.Add(
            FormatMarkupExtension,
            MigrationStatus.Approximate,
            format ? ValuesNotParsed + " x:Bind values and x: attributes are kept on one line." : ValuesNotParsed,
            (ConfigurationKeys.FormatMarkupExtensions, true),
            (ConfigurationKeys.WrapMarkupExtensions, format ? "always" : "none"),
            (ConfigurationKeys.SeparateMarkupExtensions, format));

        if (!format)
        {
            context.Add(NoNewLineMarkupExtensions, MigrationStatus.Ignored, "Only used with FormatMarkupExtension.");
            return;
        }

        var names = SplitList((string)context[NoNewLineMarkupExtensions].Value!);
        var valid = names.Where(static x => XamlNames.IsValidElementName(x) && (x != BindExtension)).Distinct(StringComparer.Ordinal).Take(XamlNames.MaxElementNames).ToList();
        var skipped = names.Where(static x => !XamlNames.IsValidElementName(x)).ToList();
        context.Add(
            NoNewLineMarkupExtensions,
            skipped.Count == 0 ? MigrationStatus.Converted : MigrationStatus.Approximate,
            skipped.Count == 0 ? null : "Invalid names were skipped: " + String.Join(", ", skipped) + ".",
            (ConfigurationKeys.NoWrapMarkupExtensions, valid));
    }

    private static void ConvertThickness(Context context)
    {
        if ((int)context[ThicknessSeparator].Value! != CommaSeparator)
        {
            AddUnsupportedUnlessFirst(context, ThicknessSeparator, "Separators are not converted.");
            context.Add(ThicknessAttributes, MigrationStatus.Ignored, "Only converted with ThicknessSeparator Comma.");
            return;
        }

        context.Add(ThicknessSeparator, MigrationStatus.Approximate, "Separators are not converted, and only spaces around commas are removed.");
        var patterns = ConvertGroups(SplitList((string)context[ThicknessAttributes].Value!));
        var message = GetMessage(patterns);
        context.Add(
            ThicknessAttributes,
            message is null ? MigrationStatus.Converted : MigrationStatus.Approximate,
            message,
            (ConfigurationKeys.ThicknessAttributes, patterns.Groups.Distinct(StringComparer.Ordinal).Take(AttributeGroupMatcher.MaxGroups).ToList()));
    }

    private static void AddUnsupportedIf(Context context, string name, string message)
    {
        if ((bool)context[name].Value!)
        {
            context.Add(name, MigrationStatus.Unsupported, message);
        }
        else
        {
            context.Add(name, MigrationStatus.Ignored, SameBehavior);
        }
    }

    private static void AddUnsupportedUnlessFirst(Context context, string name, string message)
    {
        if ((int)context[name].Value! == 0)
        {
            context.Add(name, MigrationStatus.Ignored, SameBehavior);
        }
        else
        {
            context.Add(name, MigrationStatus.Unsupported, message);
        }
    }

    private static GroupConversion ConvertGroups(IEnumerable<string> source)
    {
        var groups = new List<string>();
        var skipped = new List<string>();
        var wildcards = new List<string>();
        foreach (var group in source)
        {
            var patterns = new List<string>();
            foreach (var pattern in SplitList(group))
            {
                if (AttributeGroupMatcher.ParseGroup(pattern) is null)
                {
                    skipped.Add(pattern);
                    continue;
                }

                patterns.Add(pattern);
                if (MayMatchPrefix(pattern) && !wildcards.Contains(pattern, StringComparer.Ordinal))
                {
                    wildcards.Add(pattern);
                }
            }

            if (patterns.Count > 0)
            {
                groups.Add(String.Join(", ", patterns));
            }
        }

        return new GroupConversion(groups, skipped, wildcards);
    }

    private static string? GetMessage(GroupConversion groups)
    {
        var messages = new List<string>();
        if (groups.Skipped.Count > 0)
        {
            messages.Add("Invalid patterns were skipped: " + String.Join(", ", groups.Skipped) + ".");
        }

        if (groups.PrefixWildcards.Count > 0)
        {
            messages.Add("XAML Styler also matches prefixed names with: " + String.Join(", ", groups.PrefixWildcards) + ".");
        }

        return messages.Count == 0 ? null : String.Join(" ", messages);
    }

    private static bool MayMatchPrefix(string pattern)
    {
        if (pattern.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }

        var wildcard = pattern.AsSpan().IndexOfAny('*', '?');
        return (wildcard >= 0) && !pattern.AsSpan(0, wildcard).Contains('.');
    }

    private static int GetIndex(string name) => Array.FindIndex(Settings, x => x.Name == name);

    private static List<string> SplitList(string value) =>
        value.Split(',').Select(static x => x.Trim()).Where(static x => x.Length > 0).ToList();

    private static bool TryParse(Setting setting, JsonElement element, out object? value)
    {
        try
        {
            return TryRead(setting, element, out value);
        }
        catch (InvalidOperationException)
        {
            value = null;
            return false;
        }
    }

    private static bool TryRead(Setting setting, JsonElement element, out object? value)
    {
        value = null;
        switch (setting.Kind)
        {
            case SettingKind.Integer when (element.ValueKind == JsonValueKind.Number) && element.TryGetInt32(out var number):
                value = number;
                return true;
            case SettingKind.Boolean when element.ValueKind is JsonValueKind.True or JsonValueKind.False:
            case SettingKind.NullableBoolean when element.ValueKind is JsonValueKind.True or JsonValueKind.False:
                value = element.GetBoolean();
                return true;
            case SettingKind.NullableBoolean when element.ValueKind == JsonValueKind.Null:
                return true;
            case SettingKind.Text when element.ValueKind == JsonValueKind.String:
                value = element.GetString();
                return true;
            case SettingKind.TextArray when element.ValueKind == JsonValueKind.String:
                value = element.GetString()!.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
                return true;
            case SettingKind.TextArray when (element.ValueKind == JsonValueKind.Array) && element.EnumerateArray().All(static x => x.ValueKind == JsonValueKind.String):
                value = element.EnumerateArray().Select(static x => x.GetString()!).ToArray();
                return true;
            case SettingKind.Enumeration when (element.ValueKind == JsonValueKind.Number) && element.TryGetInt32(out var index) && (index >= 0) && (index < setting.Names!.Length):
                value = index;
                return true;
            case SettingKind.Enumeration when element.ValueKind == JsonValueKind.String:
                var found = Array.FindIndex(setting.Names!, x => x.Equals(element.GetString(), StringComparison.OrdinalIgnoreCase));
                value = found;
                return found >= 0;
            default:
                return false;
        }
    }

    private static string FormatValue(Setting setting, object? value) => value switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        int i when setting.Kind == SettingKind.Enumeration => setting.Names![i],
        int i => i.ToString(CultureInfo.InvariantCulture),
        string[] items => String.Format(CultureInfo.InvariantCulture, "[{0} items]", items.Length),
        string text => "\"" + String.Join(" ", text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)) + "\"",
        _ => value.ToString() ?? string.Empty
    };

    private static string FormatTarget(object? value) => value switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        int i => i.ToString(CultureInfo.InvariantCulture),
        string text => "\"" + text + "\"",
        IReadOnlyCollection<string> items => String.Format(CultureInfo.InvariantCulture, "[{0} items]", items.Count),
        _ => value.ToString() ?? string.Empty
    };

    private sealed record Setting(string Name, SettingKind Kind, object? Default, string[]? Names = null);

    private sealed record SettingValue(Setting Setting, object? Value, int? Line, bool HasRawControlCharacter);

    private sealed record GroupConversion(List<string> Groups, List<string> Skipped, List<string> PrefixWildcards);

    private sealed class Context(Dictionary<string, SettingValue> values)
    {
        public List<MigrationItem> Items { get; } = [];

        public Dictionary<string, object?> Configuration { get; } = new(StringComparer.Ordinal);

        public SettingValue this[string name] => values[name];

        public void Add(string name, MigrationStatus status, string? message, params (string Key, object? Value)[] targets)
        {
            var value = values[name];
            if (value.HasRawControlCharacter)
            {
                message = message is null ? "Line breaks in the string were accepted." : message + " Line breaks in the string were accepted.";
            }

            AddItem(name, FormatValue(value.Setting, value.Value), value.Line, status, message, targets);
        }

        public void AddBehavior(string name, string value, MigrationStatus status, string message, params (string Key, object? Value)[] targets) =>
            AddItem(name, value, null, status, message, targets);

        private void AddItem(string name, string value, int? line, MigrationStatus status, string? message, (string Key, object? Value)[] targets)
        {
            foreach (var (key, target) in targets)
            {
                Configuration[key] = target;
            }

            var targetText = targets.Length == 0 ? null : String.Join(", ", targets.Select(static x => x.Key + " = " + FormatTarget(x.Value)));
            Items.Add(new MigrationItem(name, value, line, status, targetText, message));
        }
    }
}
