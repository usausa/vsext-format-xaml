namespace BeaverKnife.FormatXaml.Core.Formatting;

internal interface IChildComparer
{
    bool CommentsCoverFollowing { get; }

    int GetSection(int index);

    int Compare(int x, int y);

    bool KeepsOrder(int x, int y);
}
