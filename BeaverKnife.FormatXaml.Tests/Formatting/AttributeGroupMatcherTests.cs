namespace BeaverKnife.FormatXaml.Core.Formatting;

public sealed class AttributeGroupMatcherTests
{
    [Theory]
    [InlineData("Name", 1)]
    [InlineData("Other", 0)]
    public void ExactPatternWinsOverWildcard(string name, int group)
    {
        Assert.Equal(group, AttributeGroupMatcher.Create(["*", "Name"]).GetGroup(name));
    }

    [Theory]
    [InlineData("Grid.Row", 1)]
    [InlineData("Grid.Column", 0)]
    public void SingleWildcardWinsOverMultipleWildcard(string name, int group)
    {
        Assert.Equal(group, AttributeGroupMatcher.Create(["Grid.*", "Grid.Ro?"]).GetGroup(name));
    }

    [Fact]
    public void MultipleWildcardWinsOverAny()
    {
        Assert.Equal(1, AttributeGroupMatcher.Create(["*", "Grid.*"]).GetGroup("Grid.Row"));
    }

    [Theory]
    [InlineData("Grid.*", "Gri*")]
    [InlineData("Gri*", "Grid.*")]
    public void SameScoreUsesFirstPattern(string first, string second)
    {
        Assert.Equal(0, AttributeGroupMatcher.Create([first, second]).GetGroup("Grid.Row"));
    }

    [Fact]
    public void DuplicateExactPatternUsesFirstGroup()
    {
        Assert.Equal(0, AttributeGroupMatcher.Create(["Name", "Name"]).GetGroup("Name"));
    }

    [Theory]
    [InlineData("Name", 0)]
    [InlineData("xmlns", 0)]
    [InlineData("x:Name", 1)]
    [InlineData("xmlns:x", 1)]
    public void PrefixIsMatchedSeparately(string name, int group)
    {
        Assert.Equal(group, AttributeGroupMatcher.Create(["*", "*:*"]).GetGroup(name));
    }

    [Theory]
    [InlineData("xmlns", 0)]
    [InlineData("xmlns:local", 0)]
    [InlineData("x:Name", 1)]
    [InlineData("s:ValidationProperty.Rules", 1)]
    public void NamespaceDeclarations(string name, int group)
    {
        Assert.Equal(group, AttributeGroupMatcher.Create(["xmlns, xmlns:*"]).GetGroup(name));
    }

    [Theory]
    [InlineData("s:ValidationProperty.Rules", 0)]
    [InlineData("t:ValidationProperty.Rules", 1)]
    [InlineData("ValidationProperty.Rules", 1)]
    public void PrefixedWildcard(string name, int group)
    {
        Assert.Equal(group, AttributeGroupMatcher.Create(["s:ValidationProperty.*"]).GetGroup(name));
    }

    [Theory]
    [InlineData("Grid", 0)]
    [InlineData("GridRow", 0)]
    [InlineData("grid", 1)]
    [InlineData("Name", 1)]
    public void WildcardIsCaseSensitiveAndMatchesEmpty(string name, int group)
    {
        Assert.Equal(group, AttributeGroupMatcher.Create(["Grid*"]).GetGroup(name));
    }

    [Fact]
    public void UnmatchedNameUsesImplicitLastGroup()
    {
        var matcher = AttributeGroupMatcher.Create(["Margin", "Padding"]);

        Assert.Equal(2, matcher.GroupCount);
        Assert.Equal(2, matcher.GetGroup("Width"));
        Assert.Equal(2, matcher.GetGroup("Width"));
    }

    [Theory]
    [InlineData("Grid.Row", 1, 0, false)]
    [InlineData("Grid.RowSpan", 1, 1, false)]
    [InlineData("Grid.Column", 1, 2, false)]
    [InlineData("Margin", 2, 1, false)]
    [InlineData("Text", 3, 0, true)]
    [InlineData("x:Uid", 4, 0, true)]
    public void RankHasPatternPosition(string name, int group, int priority, bool catchAll)
    {
        var matcher = AttributeGroupMatcher.Create(["x:Name", "Grid.Row, Grid.RowSpan, Grid.Column", "Padding, Marg?n", "*"]);

        Assert.Equal(new AttributeRank(group, priority, catchAll), matcher.GetRank(name));
    }

    [Theory]
    [InlineData("Margin", false)]
    [InlineData("Grid.Row", false)]
    [InlineData("s:ValidationProperty.Key", false)]
    [InlineData("cm:Shadow.Color", true)]
    [InlineData("Text", true)]
    [InlineData("x:Name", true)]
    public void CatchAllPatternsAreMarked(string name, bool catchAll)
    {
        var matcher = AttributeGroupMatcher.Create(["Margin", "Grid.*", "s:ValidationProperty.*", "cm:*", "*", "*:*"]);

        Assert.Equal(catchAll, matcher.GetRank(name).CatchAll);
    }

    [Theory]
    [InlineData("a", new[] { "a" })]
    [InlineData("  a ,b  ", new[] { "a", "b" })]
    [InlineData("xmlns, xmlns:*", new[] { "xmlns", "xmlns:*" })]
    [InlineData("a\n,\n b", new[] { "a", "b" })]
    public void ValidGroupIsParsed(string group, string[] expected)
    {
        Assert.Equal(expected, AttributeGroupMatcher.ParseGroup(group));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a,,b")]
    [InlineData("a,")]
    [InlineData("a b")]
    [InlineData("a:b:c")]
    [InlineData(":a")]
    [InlineData("a:")]
    public void InvalidGroupIsRejected(string group)
    {
        Assert.Null(AttributeGroupMatcher.ParseGroup(group));
    }

    [Fact]
    public void LongPatternIsRejected()
    {
        Assert.NotNull(AttributeGroupMatcher.ParseGroup(new string('a', AttributeGroupMatcher.MaxPatternLength)));
        Assert.Null(AttributeGroupMatcher.ParseGroup(new string('a', AttributeGroupMatcher.MaxPatternLength + 1)));
    }

    [Fact]
    public void LimitsAreChecked()
    {
        Assert.Throws<ArgumentException>(() => AttributeGroupMatcher.Create(Enumerable.Repeat("a", AttributeGroupMatcher.MaxGroups + 1).ToList()));
        Assert.Throws<ArgumentException>(() => AttributeGroupMatcher.Create([String.Join(',', Enumerable.Range(0, AttributeGroupMatcher.MaxPatterns + 1).Select(static x => $"a{x}"))]));
        Assert.Throws<ArgumentException>(() => AttributeGroupMatcher.Create(["a b"]));
    }
}
