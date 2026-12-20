namespace BeaverKnife.FormatXaml.Core.Syntax;

public sealed class XamlValidatorTests
{
    [Theory]
    [InlineData("<ContentPage x:Class=\"Example.MainPage\">\n    <Label Text=\"{ProductName}\" />\n</ContentPage>")]
    [InlineData("<ContentPage>\n    <controls:TagView x:DataType=\"Tag\" />\n</ContentPage>")]
    [InlineData("<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" x:Class=\"Example.MainWindow\" />")]
    [InlineData("<Label a:Tag=\"1\" b:Tag=\"2\" />")]
    [InlineData("<Label x:Name=\"A\" xml:space=\"preserve\" />")]
    public void UndeclaredPrefixesAreAccepted(string source)
    {
        Assert.Null(XamlValidator.Validate(source));
    }

    [Fact]
    public void ExplicitDeclarationsAreAccepted()
    {
        const string source =
            """
            <ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
                         xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
                         x:Class="Example.MainPage">
                <Label x:Name="Title" />
            </ContentPage>
            """;

        Assert.Null(XamlValidator.Validate(source));
    }

    [Fact]
    public void RedefinedPrefixIsAccepted()
    {
        const string source =
            """
            <ContentPage x:Class="Example.MainPage">
                <local:View xmlns:local="clr-namespace:Example" xmlns:x="urn:other" x:Value="1" />
            </ContentPage>
            """;

        Assert.Null(XamlValidator.Validate(source));
    }

    [Fact]
    public void DuplicateAttributeIsReportedAtOriginalPosition()
    {
        const string source =
            """
            <ContentPage x:Class="Example.MainPage">
                <Label Text="A" Text="B" />
            </ContentPage>
            """;

        var diagnostic = XamlValidator.Validate(source);

        Assert.NotNull(diagnostic);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal(21, diagnostic.Column);
    }

    [Fact]
    public void DuplicateAttributeWithUndeclaredPrefixIsReportedAtOriginalPosition()
    {
        const string source =
            """
            <ContentPage x:Class="Example.MainPage">
                <Label x:Name="A" x:Name="B" />
            </ContentPage>
            """;

        var diagnostic = XamlValidator.Validate(source);

        Assert.NotNull(diagnostic);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal(23, diagnostic.Column);
    }

    [Theory]
    [InlineData("<x:Code></y:Code>")]
    [InlineData("<a:b:c />")]
    [InlineData("<Grid xmlns:a=\"\" a:Tag=\"1\" />")]
    [InlineData("<Label Text=\"a && b\" />")]
    [InlineData("<Label Text=\"a < b\" />")]
    public void InvalidXmlIsRejected(string source)
    {
        Assert.NotNull(XamlValidator.Validate(source));
    }

    [Fact]
    public void DocumentTypeDefinitionIsRejected()
    {
        const string source =
            """
            <!DOCTYPE ContentPage [<!ENTITY e "x">]>
            <ContentPage x:Class="Example.MainPage" />
            """;

        Assert.NotNull(XamlValidator.Validate(source));
    }
}
