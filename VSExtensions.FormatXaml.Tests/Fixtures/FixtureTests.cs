namespace VSExtensions.FormatXaml.Core.Fixtures;

using VSExtensions.FormatXaml.Core.Formatting;

public sealed class FixtureTests
{
    public static TheoryData<string> Cases => FixtureCase.Discover();

    [Theory]
    [MemberData(nameof(Cases))]
    public void FixtureProducesExpectedOutput(string name)
    {
        var fixture = FixtureCase.Load(name);
        var token = TestContext.Current.CancellationToken;

        var result = XamlFormatter.Format(fixture.Input, fixture.Options, token);

        Assert.Equal(fixture.Status, result.Status);
        Assert.Equal(fixture.Diagnostics, result.Diagnostics.Select(static x => x.Code));
        Assert.True(TextEdits.IsValid(fixture.Input, result.Edits));
        var output = TextEdits.Apply(fixture.Input, result.Edits);
        Assert.Equal(fixture.Expected, output);

        if (result.Status == FormatStatus.Success)
        {
            var second = XamlFormatter.Format(output, fixture.Options, token);
            Assert.Equal(FormatStatus.Success, second.Status);
            Assert.Empty(second.Edits);
        }
    }

    [Fact]
    public void FixturesAreDiscovered()
    {
        Assert.NotEmpty(FixtureCase.Discover());
    }
}
