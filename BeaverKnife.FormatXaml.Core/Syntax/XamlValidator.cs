namespace BeaverKnife.FormatXaml.Core.Syntax;

using System.Runtime.InteropServices;
using System.Xml;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public static class XamlValidator
{
    private const string DocumentTypeDeclaration = "<!DOCTYPE";

    private const string UndeclaredNamespace = "urn:format-xaml:undeclared:";

    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        CheckCharacters = true
    };

    public static Diagnostic? Validate(string source)
    {
        var nameTable = new NameTable();
        var context = new XmlParserContext(nameTable, new LenientNamespaceManager(nameTable), null, XmlSpace.None);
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

    private sealed class LenientNamespaceManager(XmlNameTable nameTable) : XmlNamespaceManager(nameTable)
    {
        private Dictionary<string, string>? undeclared;

        public override string? LookupNamespace(string prefix)
        {
            if (base.LookupNamespace(prefix) is { } uri)
            {
                return uri;
            }

            undeclared ??= new Dictionary<string, string>(StringComparer.Ordinal);
            ref var placeholder = ref CollectionsMarshal.GetValueRefOrAddDefault(undeclared, prefix, out var exists);
            if (!exists)
            {
                placeholder = NameTable!.Add(UndeclaredNamespace + prefix);
            }

            return placeholder;
        }
    }
}
