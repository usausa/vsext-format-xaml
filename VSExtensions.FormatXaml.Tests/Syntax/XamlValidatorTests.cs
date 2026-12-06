namespace VSExtensions.FormatXaml.Core.Syntax;

public sealed class XamlValidatorTests
{
    private const string ImplicitPage =
        """
        <ContentPage x:Class="Example.MainPage">
            <Label Text="{ProductName}" />
        </ContentPage>
        """;

    [Fact]
    public void ImplicitNamespacesAreAcceptedInMaui11()
    {
        Assert.Null(XamlValidator.Validate(ImplicitPage, XamlDialect.Maui11));
    }

    [Fact]
    public void ImplicitNamespacesAreRejectedInXml()
    {
        var diagnostic = XamlValidator.Validate(ImplicitPage, XamlDialect.Xml);

        Assert.NotNull(diagnostic);
        Assert.Equal(1, diagnostic.Line);
        Assert.Equal(14, diagnostic.Column);
    }

    [Fact]
    public void ExplicitDeclarationsAreAcceptedInMaui11()
    {
        const string source =
            """
            <ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
                         xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
                         x:Class="Example.MainPage">
                <Label x:Name="Title" />
            </ContentPage>
            """;

        Assert.Null(XamlValidator.Validate(source, XamlDialect.Maui11));
    }

    [Fact]
    public void RedefinedPrefixIsAcceptedInMaui11()
    {
        const string source =
            """
            <ContentPage x:Class="Example.MainPage">
                <local:View xmlns:local="clr-namespace:Example" xmlns:x="urn:other" x:Value="1" />
            </ContentPage>
            """;

        Assert.Null(XamlValidator.Validate(source, XamlDialect.Maui11));
    }

    [Fact]
    public void UndeclaredPrefixIsReportedAtOriginalPosition()
    {
        const string source =
            """
            <ContentPage x:Class="Example.MainPage">
                <local:View />
            </ContentPage>
            """;

        var diagnostic = XamlValidator.Validate(source, XamlDialect.Maui11);

        Assert.NotNull(diagnostic);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal(6, diagnostic.Column);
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

        var diagnostic = XamlValidator.Validate(source, XamlDialect.Maui11);

        Assert.NotNull(diagnostic);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal(21, diagnostic.Column);
    }

    [Fact]
    public void DuplicateExpandedNameWithImplicitNamespaceIsReported()
    {
        const string source =
            """
            <ContentPage x:Class="Example.MainPage" xmlns:y="http://schemas.microsoft.com/winfx/2009/xaml">
                <Label x:Name="A" y:Name="B" />
            </ContentPage>
            """;

        Assert.NotNull(XamlValidator.Validate(source, XamlDialect.Maui11));
    }

    [Fact]
    public void DocumentTypeDefinitionIsRejected()
    {
        const string source =
            """
            <!DOCTYPE ContentPage [<!ENTITY e "x">]>
            <ContentPage x:Class="Example.MainPage" />
            """;

        Assert.NotNull(XamlValidator.Validate(source, XamlDialect.Maui11));
    }
}
