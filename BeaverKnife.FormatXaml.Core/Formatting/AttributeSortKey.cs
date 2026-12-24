namespace BeaverKnife.FormatXaml.Core.Formatting;

internal readonly record struct AttributeSortKey(int FirstLine, AttributeRank Rank) : IComparable<AttributeSortKey>
{
    public int CompareTo(AttributeSortKey other)
    {
        var result = FirstLine.CompareTo(other.FirstLine);
        if (result == 0)
        {
            result = Rank.Group.CompareTo(other.Rank.Group);
        }

        return result != 0 ? result : Rank.Priority.CompareTo(other.Rank.Priority);
    }
}
