namespace BeaverKnife.FormatXaml.Core.Syntax;

using System.Globalization;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public static class XamlScanner
{
    public const int MaxDepth = 512;

    public const string XamlNamespace = "http://schemas.microsoft.com/winfx/2009/xaml";

    public const string LegacyXamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    internal const string XmlSpace = "xml:space";

    private const int CancellationInterval = 1024;

    private const string CommentStart = "<!--";

    private const string CommentEnd = "-->";

    private const string CDataStart = "<![CDATA[";

    private const string CDataEnd = "]]>";

    private const string ProcessingInstructionStart = "<?";

    private const string ProcessingInstructionEnd = "?>";

    private const string EndTagStart = "</";

    private const string Xmlns = "xmlns";

    private const string XmlnsPrefix = "xmlns:";

    private const string Preserve = "preserve";

    private const string CodeElement = "Code";

    private const string FormatterOff = "@formatter:off";

    private const string FormatterOn = "@formatter:on";

    public static XamlScanResult Scan(string source, CancellationToken cancellationToken)
    {
        var tokens = new XamlToken[(source.AsSpan().Count('<') * 2) + 1];
        var count = 0;
        var attributes = new List<XamlAttributeToken>();
        var namespaces = new List<(string Prefix, string Uri)>();
        var elements = new Stack<(int NamespaceCount, bool IsPreserved)>();
        var excluded = false;
        var position = 0;
        while (position < source.Length)
        {
            if ((count % CancellationInterval) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var parentPreserved = (elements.Count > 0) && elements.Peek().IsPreserved;
            if (source[position] != '<')
            {
                var textEnd = source.IndexOf('<', position);
                textEnd = textEnd < 0 ? source.Length : textEnd;
                tokens[count++] = new XamlToken(XamlTokenKind.Text, new TextRange(position, textEnd - position)) { IsPreserved = parentPreserved };
                position = textEnd;
            }
            else if (StartsWith(source, position, CommentStart))
            {
                tokens[count] = CreateDelimited(source, position, CommentStart, CommentEnd, XamlTokenKind.Comment, parentPreserved);
                position = tokens[count++].Range.End;
            }
            else if (StartsWith(source, position, CDataStart))
            {
                tokens[count] = CreateDelimited(source, position, CDataStart, CDataEnd, XamlTokenKind.CData, parentPreserved);
                position = tokens[count++].Range.End;
            }
            else if (StartsWith(source, position, ProcessingInstructionStart))
            {
                tokens[count] = CreateDelimited(source, position, ProcessingInstructionStart, ProcessingInstructionEnd, XamlTokenKind.ProcessingInstruction, parentPreserved);
                position = tokens[count++].Range.End;
            }
            else if (StartsWith(source, position, EndTagStart))
            {
                var end = source.IndexOf('>', position) + 1;
                var nameStart = position + EndTagStart.Length;
                var nameEnd = SkipName(source, nameStart);
                tokens[count++] = new XamlToken(XamlTokenKind.EndTag, new TextRange(position, end - position))
                {
                    Name = new TextRange(nameStart, nameEnd - nameStart),
                    IsPreserved = parentPreserved
                };

                var (elementNamespaceCount, _) = elements.Pop();
                namespaces.RemoveRange(elementNamespaceCount, namespaces.Count - elementNamespaceCount);
                position = end;
            }
            else
            {
                tokens[count] = ScanStartTag(source, position, parentPreserved, namespaces, attributes, out var namespaceCount);
                ref readonly var token = ref tokens[count++];
                if (token.IsEmptyElement)
                {
                    namespaces.RemoveRange(namespaceCount, namespaces.Count - namespaceCount);
                }
                else
                {
                    elements.Push((namespaceCount, token.IsPreserved));
                    if (elements.Count > MaxDepth)
                    {
                        return new XamlScanResult(tokens.AsMemory(0, count), CreateDepthDiagnostic(source, position));
                    }
                }

                position = token.Range.End;
            }

            ref var last = ref tokens[count - 1];
            if ((last.Kind == XamlTokenKind.Comment) && IsMarker(source.AsSpan(last.Range.Offset, last.Range.Length), excluded ? FormatterOn : FormatterOff))
            {
                if (excluded)
                {
                    IncludeWhitespace(source, ref tokens[count - 2]);
                }

                excluded = !excluded;
            }
            else if (excluded)
            {
                last = last with { IsExcluded = true };
            }
        }

        if (excluded)
        {
            IncludeWhitespace(source, ref tokens[count - 1]);
        }

        return new XamlScanResult(tokens.AsMemory(0, count), null);
    }

    private static XamlToken ScanStartTag(string source, int position, bool parentPreserved, List<(string Prefix, string Uri)> namespaces, List<XamlAttributeToken> attributes, out int namespaceCount)
    {
        namespaceCount = namespaces.Count;

        var nameStart = position + 1;
        var index = SkipName(source, nameStart);
        var name = new TextRange(nameStart, index - nameStart);

        attributes.Clear();
        var preserve = false;
        bool isEmpty;
        while (true)
        {
            index = SkipWhitespace(source, index);
            if (source[index] == '>')
            {
                index++;
                isEmpty = false;
                break;
            }

            if (source[index] == '/')
            {
                index += 2;
                isEmpty = true;
                break;
            }

            var attributeStart = index;
            while (!IsWhitespace(source[index]) && (source[index] != '='))
            {
                index++;
            }

            var attributeName = source.AsSpan(attributeStart, index - attributeStart);
            while ((source[index] != '"') && (source[index] != '\''))
            {
                index++;
            }

            var valueEnd = source.IndexOf(source[index], index + 1) + 1;
            var attribute = new XamlAttributeToken(new TextRange(attributeStart, attributeName.Length), new TextRange(index, valueEnd - index));
            attributes.Add(attribute);

            var value = source.AsSpan(index + 1, valueEnd - index - 2);
            if (attributeName.SequenceEqual(Xmlns))
            {
                namespaces.Add((string.Empty, value.ToString()));
            }
            else if (attributeName.StartsWith(XmlnsPrefix, StringComparison.Ordinal))
            {
                namespaces.Add((attributeName[XmlnsPrefix.Length..].ToString(), value.ToString()));
            }
            else if (attributeName.SequenceEqual(XmlSpace) && value.Trim(" \t\r\n").SequenceEqual(Preserve))
            {
                preserve = true;
            }

            index = valueEnd;
        }

        return new XamlToken(XamlTokenKind.StartTag, new TextRange(position, index - position))
        {
            Name = name,
            Attributes = [.. attributes],
            IsEmptyElement = isEmpty,
            IsPreserved = parentPreserved || preserve || IsCodeElement(source.AsSpan(name.Offset, name.Length), namespaces)
        };
    }

    private static bool IsCodeElement(ReadOnlySpan<char> name, List<(string Prefix, string Uri)> namespaces)
    {
        var separator = name.IndexOf(':');
        var localName = separator < 0 ? name : name[(separator + 1)..];
        if (!localName.SequenceEqual(CodeElement))
        {
            return false;
        }

        var prefix = separator < 0 ? [] : name[..separator];
        for (var i = namespaces.Count - 1; i >= 0; i--)
        {
            if (prefix.SequenceEqual(namespaces[i].Prefix))
            {
                var uri = namespaces[i].Uri;
                return (uri == XamlNamespace) || (uri == LegacyXamlNamespace);
            }
        }

        return !prefix.IsEmpty;
    }

    private static XamlToken CreateDelimited(string source, int position, string start, string end, XamlTokenKind kind, bool isPreserved)
    {
        var next = source.IndexOf(end, position + start.Length, StringComparison.Ordinal) + end.Length;
        return new XamlToken(kind, new TextRange(position, next - position)) { IsPreserved = isPreserved };
    }

    private static bool IsMarker(ReadOnlySpan<char> comment, string marker)
    {
        var text = comment[CommentStart.Length..].TrimStart(" \t\r\n");
        return text.StartsWith(marker, StringComparison.Ordinal) && !IsWordCharacter(text[marker.Length]);
    }

    private static bool IsWordCharacter(char c) => Char.IsLetterOrDigit(c) || (c == '_');

    private static void IncludeWhitespace(string source, ref XamlToken token)
    {
        if ((token.Kind == XamlTokenKind.Text) && XmlWhitespace.IsWhitespace(source.AsSpan(token.Range.Offset, token.Range.Length)))
        {
            token = token with { IsExcluded = false };
        }
    }

    private static Diagnostic CreateDepthDiagnostic(string source, int offset)
    {
        var (line, column) = TextPosition.ToLineColumn(source, offset);
        var message = String.Format(CultureInfo.InvariantCulture, "Element depth exceeds {0}.", MaxDepth);
        return new Diagnostic(DiagnosticCodes.LimitExceeded, DiagnosticSeverity.Error, message, line, column, offset, null);
    }

    private static bool StartsWith(string source, int position, string value) =>
        source.AsSpan(position).StartsWith(value, StringComparison.Ordinal);

    private static int SkipName(string source, int index)
    {
        while ((index < source.Length) && !IsWhitespace(source[index]) && (source[index] is not ('/' or '>')))
        {
            index++;
        }

        return index;
    }

    private static int SkipWhitespace(string source, int index)
    {
        while (IsWhitespace(source[index]))
        {
            index++;
        }

        return index;
    }

    private static bool IsWhitespace(char c) => XmlWhitespace.IsWhitespace(c);
}
