namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Fixtures;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class FormattingInvariantTests
{
    private static readonly Dictionary<string, Func<FormatterOptions, FormatterOptions>> Variants = new(StringComparer.Ordinal)
    {
        ["default"] = static x => x,
        ["none"] = static x => x with { WrapMode = WrapMode.None },
        ["nextLine"] = static x => x with { FirstAttributeOnSameLine = false },
        ["indent"] = static x => x with { AttributeIndent = AttributeIndent.Indent },
        ["unlimited"] = static x => x with { MaxAttributesPerLine = null },
        ["perLine3"] = static x => x with { MaxAttributesOnOneLine = 0, MaxAttributesPerLine = 3 },
        ["tab"] = static x => x with { IndentStyle = IndentStyle.Tab }
    };

    public static TheoryData<string, string> Cases
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var name in FixtureCase.Discover().Select(static x => x.Data))
            {
                if (FixtureCase.Load(name).Status != FormatStatus.Success)
                {
                    continue;
                }

                foreach (var variant in Variants.Keys)
                {
                    data.Add(name, variant);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void FormattingKeepsInvariants(string name, string variant)
    {
        var fixture = FixtureCase.Load(name);
        var options = Variants[variant](fixture.Options);
        var token = TestContext.Current.CancellationToken;

        var result = XamlFormatter.Format(fixture.Input, options, token);
        Assert.Equal(FormatStatus.Success, result.Status);
        var output = TextEdits.Apply(fixture.Input, result.Edits);

        var second = XamlFormatter.Format(output, options, token);
        Assert.Equal(FormatStatus.Success, second.Status);
        Assert.Empty(second.Edits);

        if (!options.SortAttributes)
        {
            Assert.Equal(RemoveWhitespace(fixture.Input), RemoveWhitespace(output));
        }

        var before = XamlScanner.Scan(fixture.Input, options.Dialect, token).Tokens;
        var after = XamlScanner.Scan(output, options.Dialect, token).Tokens;
        Assert.Equal(before.Count, after.Count);
        for (var i = 0; i < before.Count; i++)
        {
            Assert.Equal(before[i].Kind, after[i].Kind);
            Assert.Equal(before[i].IsProtected, after[i].IsProtected);
            if ((before[i].Kind != XamlTokenKind.StartTag) || before[i].IsProtected)
            {
                Assert.Equal(Text(fixture.Input, before[i].Range), Text(output, after[i].Range));
                continue;
            }

            Assert.Equal(Text(fixture.Input, before[i].Name), Text(output, after[i].Name));
            Assert.Equal(before[i].IsEmptyElement, after[i].IsEmptyElement);
            var expected = before[i].Attributes.Select(x => Text(fixture.Input, x.Range));
            var actual = after[i].Attributes.Select(x => Text(output, x.Range));
            if (options.SortAttributes)
            {
                expected = expected.Order(StringComparer.Ordinal);
                actual = actual.Order(StringComparer.Ordinal);
            }

            Assert.Equal(expected, actual);
        }
    }

    private static string Text(string source, TextRange range) => source.Substring(range.Offset, range.Length);

    private static string RemoveWhitespace(string source) => string.Concat(source.Where(static x => !Char.IsWhiteSpace(x)));
}
