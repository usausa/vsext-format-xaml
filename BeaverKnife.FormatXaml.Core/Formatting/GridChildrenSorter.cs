namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Globalization;

using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed class GridChildrenSorter : IChildComparer
{
    public const string AttributePrefix = "Grid.";

    private const string Grid = "Grid";

    private const string RowAttribute = "Row";

    private const string ColumnAttribute = "Column";

    private const string RowSpanAttribute = "RowSpan";

    private const string ColumnSpanAttribute = "ColumnSpan";

    private const string RowDefinitions = "RowDefinitions";

    private const string ColumnDefinitions = "ColumnDefinitions";

    private const string RowDefinition = "RowDefinition";

    private const string ColumnDefinition = "ColumnDefinition";

    private readonly string source;

    private readonly int[] ends;

    private readonly ChildOrder order;

    private readonly List<Cell> cells = [];

    private int rows;

    private int columns;

    public GridChildrenSorter(string source, int[] ends)
    {
        this.source = source;
        this.ends = ends;
        order = new ChildOrder(this);
    }

    public bool CommentsCoverFollowing => true;

    public void Sort(ReadOnlySpan<XamlToken> tokens, int index, ReadOnlySpan<ChildElement> children, Span<int> sequence, Span<int> gaps, CancellationToken cancellationToken)
    {
        ref readonly var grid = ref tokens[index];
        if (!XamlNames.GetLocalName(source, grid.Name).SequenceEqual(Grid) || !ReadDefinitions(in grid))
        {
            return;
        }

        cells.Clear();
        foreach (var child in sequence)
        {
            var cell = default(Cell);
            if (!(children[child].IsProperty ? ReadDefinitions(tokens, children[child].Index) : TryReadCell(tokens, children[child].Index, out cell)))
            {
                return;
            }

            cells.Add(cell);
        }

        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            cells[i] = cell with
            {
                Rows = CreateTrack(cell.Row, cell.RowSpan, rows),
                Columns = CreateTrack(cell.Column, cell.ColumnSpan, columns)
            };
        }

        order.Sort(children, sequence, gaps, cancellationToken);
    }

    public int GetSection(int index) => cells[index].IsDefined ? 0 : -1;

    public int Compare(int x, int y)
    {
        var left = cells[x];
        var right = cells[y];
        var result = left.Row.CompareTo(right.Row);
        return result != 0 ? result : left.Column.CompareTo(right.Column);
    }

    public bool KeepsOrder(int x, int y)
    {
        var left = cells[x];
        var right = cells[y];
        var sharesRow = left.Rows.Intersects(right.Rows);
        var sharesColumn = left.Columns.Intersects(right.Columns);
        return (sharesRow && sharesColumn) ||
            (left.IsSpanned && right.IsSpanned) ||
            (sharesRow && (left.Rows.IsSpanned || right.Rows.IsSpanned)) ||
            (sharesColumn && (left.Columns.IsSpanned || right.Columns.IsSpanned));
    }

    private bool ReadDefinitions(in XamlToken token)
    {
        rows = 1;
        columns = 1;
        foreach (ref readonly var attribute in token.Attributes.AsSpan())
        {
            var name = source.AsSpan(attribute.Name.Offset, attribute.Name.Length);
            if (name.SequenceEqual(RowDefinitions) && !TryCount(GetValue(attribute), out rows))
            {
                return false;
            }

            if (name.SequenceEqual(ColumnDefinitions) && !TryCount(GetValue(attribute), out columns))
            {
                return false;
            }
        }

        return true;
    }

    private bool ReadDefinitions(ReadOnlySpan<XamlToken> tokens, int index)
    {
        var name = XamlNames.GetLocalName(source, tokens[index].Name);
        if (!name.StartsWith(AttributePrefix, StringComparison.Ordinal))
        {
            return true;
        }

        name = name[AttributePrefix.Length..];
        if (name.SequenceEqual(RowDefinitions))
        {
            return TryCount(tokens, index, RowDefinition, out rows);
        }

        return !name.SequenceEqual(ColumnDefinitions) || TryCount(tokens, index, ColumnDefinition, out columns);
    }

    private bool TryCount(ReadOnlySpan<XamlToken> tokens, int index, string name, out int count)
    {
        count = 0;
        for (var i = index + 1; i < ends[index]; i++)
        {
            ref readonly var token = ref tokens[i];
            if (token.Kind == XamlTokenKind.StartTag)
            {
                if (!XamlNames.GetLocalName(source, token.Name).SequenceEqual(name))
                {
                    return false;
                }

                count++;
                i = ends[i];
            }
            else if ((token.Kind != XamlTokenKind.Comment) && !XmlWhitespace.IsWhitespace(source.AsSpan(token.Range.Offset, token.Range.Length)))
            {
                return false;
            }
        }

        count = Math.Max(count, 1);
        return true;
    }

    private static bool TryCount(ReadOnlySpan<char> value, out int count)
    {
        count = 0;
        if (value.Contains('{'))
        {
            return false;
        }

        var previous = true;
        foreach (var c in value)
        {
            var separator = (c == ',') || XmlWhitespace.IsWhitespace(c);
            if (previous && !separator)
            {
                count++;
            }

            previous = separator;
        }

        count = Math.Max(count, 1);
        return true;
    }

    private bool TryReadCell(ReadOnlySpan<XamlToken> tokens, int index, out Cell cell)
    {
        cell = default;
        var row = 0;
        var column = 0;
        var rowSpan = 1;
        var columnSpan = 1;
        foreach (ref readonly var attribute in tokens[index].Attributes.AsSpan())
        {
            var name = XamlNames.GetLocalName(source, attribute.Name);
            if (!name.StartsWith(AttributePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            name = name[AttributePrefix.Length..];
            var value = GetValue(attribute);
            if ((name.SequenceEqual(RowAttribute) && !TryParse(value, out row)) ||
                (name.SequenceEqual(ColumnAttribute) && !TryParse(value, out column)) ||
                (name.SequenceEqual(RowSpanAttribute) && !TryParse(value, out rowSpan)) ||
                (name.SequenceEqual(ColumnSpanAttribute) && !TryParse(value, out columnSpan)))
            {
                return false;
            }
        }

        for (var i = index + 1; i < ends[index]; i++)
        {
            if (tokens[i].Kind != XamlTokenKind.StartTag)
            {
                continue;
            }

            var name = XamlNames.GetLocalName(source, tokens[i].Name);
            if (name.StartsWith(AttributePrefix, StringComparison.Ordinal) && (name[AttributePrefix.Length..] is RowAttribute or ColumnAttribute or RowSpanAttribute or ColumnSpanAttribute))
            {
                return false;
            }

            i = ends[i];
        }

        cell = new Cell(row, column, Math.Max(rowSpan, 1), Math.Max(columnSpan, 1));
        return true;
    }

    private static Track CreateTrack(int start, int span, int count)
    {
        start = Math.Min(start, count - 1);
        return new Track(start, start + Math.Min(span, count - start));
    }

    private static bool TryParse(ReadOnlySpan<char> value, out int number) =>
        Int32.TryParse(value.Trim(" \t\r\n"), NumberStyles.None, CultureInfo.InvariantCulture, out number);

    private ReadOnlySpan<char> GetValue(in XamlAttributeToken attribute) => source.AsSpan(attribute.Value.Offset + 1, attribute.Value.Length - 2);

    private readonly record struct Track(int Start, int End)
    {
        public bool IsSpanned => End - Start > 1;

        public bool Intersects(Track other) => (Start < other.End) && (other.Start < End);
    }

    private readonly record struct Cell(int Row, int Column, int RowSpan, int ColumnSpan)
    {
        public Track Rows { get; init; }

        public Track Columns { get; init; }

        public bool IsDefined => RowSpan > 0;

        public bool IsSpanned => Rows.IsSpanned || Columns.IsSpanned;
    }
}
