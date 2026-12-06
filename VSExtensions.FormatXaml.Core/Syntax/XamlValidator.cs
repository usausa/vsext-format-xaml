namespace VSExtensions.FormatXaml.Core.Syntax;

using System.Xml;

using VSExtensions.FormatXaml.Core.Diagnostics;

public static class XamlValidator
{
    public const string MauiNamespace = "http://schemas.microsoft.com/dotnet/2021/maui";

    public const string XamlNamespace = "http://schemas.microsoft.com/winfx/2009/xaml";

    private const string DocumentTypeDeclaration = "<!DOCTYPE";

    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        CheckCharacters = true
    };

    public static Diagnostic? Validate(string source, XamlDialect dialect)
    {
        var nameTable = new NameTable();
        var namespaceManager = new XmlNamespaceManager(nameTable);
        if (dialect == XamlDialect.Maui11)
        {
            namespaceManager.AddNamespace(string.Empty, MauiNamespace);
            namespaceManager.AddNamespace("x", XamlNamespace);
        }

        var context = new XmlParserContext(nameTable, namespaceManager, null, XmlSpace.None);
        using var reader = XmlReader.Create(new StringReader(source), Settings, context);
        try
        {
            while (reader.Read())
            {
            }

            return null;
        }
        catch (XmlException ex)
        {
            if (ex.LineNumber == 0)
            {
                var documentType = source.IndexOf(DocumentTypeDeclaration, StringComparison.Ordinal);
                if (documentType >= 0)
                {
                    var (line, column) = TextPosition.ToLineColumn(source, documentType);
                    return new Diagnostic(DiagnosticCodes.UnsupportedInput, DiagnosticSeverity.Error, ex.Message, line, column, documentType, DocumentTypeDeclaration.Length);
                }

                return new Diagnostic(DiagnosticCodes.InvalidStructure, DiagnosticSeverity.Error, ex.Message, null, null, null, null);
            }

            var offset = TextPosition.ToOffset(source, ex.LineNumber, ex.LinePosition);
            return new Diagnostic(DiagnosticCodes.InvalidStructure, DiagnosticSeverity.Error, ex.Message, ex.LineNumber, ex.LinePosition, offset, null);
        }
    }
}
