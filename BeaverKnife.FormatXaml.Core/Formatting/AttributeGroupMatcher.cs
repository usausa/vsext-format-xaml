namespace BeaverKnife.FormatXaml.Core.Formatting;

public sealed class AttributeGroupMatcher
{
    public const int MaxGroups = 1024;

    public const int MaxPatterns = 4096;

    public const int MaxPatternLength = 256;

    private const int ExactScore = 4;

    private const int SingleWildcardScore = 3;

    private const int MultipleWildcardScore = 2;

    private const int AnyScore = 1;

    private readonly Dictionary<string, AttributeRank> exact = new(StringComparer.Ordinal);

    private readonly List<WildcardRule> wildcards = [];

    private readonly Dictionary<string, AttributeRank> cache = new(StringComparer.Ordinal);

    private readonly Dictionary<string, AttributeRank>.AlternateLookup<ReadOnlySpan<char>> cacheLookup;

    private AttributeGroupMatcher(int groupCount)
    {
        GroupCount = groupCount;
        cacheLookup = cache.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    public int GroupCount { get; }

    public static AttributeGroupMatcher Create(IReadOnlyList<string> groups)
    {
        if (groups.Count > MaxGroups)
        {
            throw new ArgumentException($"The number of attribute groups exceeds {MaxGroups}.", nameof(groups));
        }

        var matcher = new AttributeGroupMatcher(groups.Count);
        var count = 0;
        for (var group = 0; group < groups.Count; group++)
        {
            var patterns = ParseGroup(groups[group]) ?? throw new ArgumentException($"Invalid attribute group '{groups[group]}'.", nameof(groups));
            count += patterns.Count;
            if (count > MaxPatterns)
            {
                throw new ArgumentException($"The number of attribute patterns exceeds {MaxPatterns}.", nameof(groups));
            }

            for (var priority = 0; priority < patterns.Count; priority++)
            {
                matcher.Add(patterns[priority], group, priority, matcher.wildcards.Count + matcher.exact.Count);
            }
        }

        matcher.wildcards.Sort(static (x, y) => x.Score != y.Score ? y.Score.CompareTo(x.Score) : x.Order.CompareTo(y.Order));
        return matcher;
    }

    public static IReadOnlyList<string>? ParseGroup(string group)
    {
        var patterns = new List<string>();
        foreach (var part in group.Split(','))
        {
            var pattern = part.Trim();
            if (!IsValidPattern(pattern))
            {
                return null;
            }

            patterns.Add(pattern);
        }

        return patterns;
    }

    public static bool IsSinglePattern(string pattern) => ParseGroup(pattern) is { Count: 1 };

    public int GetGroup(ReadOnlySpan<char> name) => GetRank(name).Group;

    public AttributeRank GetRank(ReadOnlySpan<char> name)
    {
        if (cacheLookup.TryGetValue(name, out var cached))
        {
            return cached;
        }

        var text = name.ToString();
        var rank = Match(text);
        cache[text] = rank;
        return rank;
    }

    private static bool IsValidPattern(string pattern)
    {
        if ((pattern.Length == 0) || (pattern.Length > MaxPatternLength))
        {
            return false;
        }

        var colons = 0;
        foreach (var c in pattern)
        {
            if (Char.IsWhiteSpace(c))
            {
                return false;
            }

            if (c == ':')
            {
                colons++;
            }
        }

        return (colons <= 1) && !pattern.StartsWith(':') && !pattern.EndsWith(':');
    }

    private static int GetScore(string pattern)
    {
        if (pattern is "*" or "*:*")
        {
            return AnyScore;
        }

        if (pattern.Contains('*', StringComparison.Ordinal))
        {
            return MultipleWildcardScore;
        }

        return pattern.Contains('?', StringComparison.Ordinal) ? SingleWildcardScore : ExactScore;
    }

    private static (string? Prefix, string Local) Split(string name)
    {
        var index = name.IndexOf(':', StringComparison.Ordinal);
        return index < 0 ? (null, name) : (name[..index], name[(index + 1)..]);
    }

    private static bool IsGlobMatch(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text)
    {
        var p = 0;
        var t = 0;
        var star = -1;
        var resume = 0;
        while (t < text.Length)
        {
            if ((p < pattern.Length) && ((pattern[p] == '?') || (pattern[p] == text[t])))
            {
                p++;
                t++;
            }
            else if ((p < pattern.Length) && (pattern[p] == '*'))
            {
                star = p++;
                resume = t;
            }
            else if (star >= 0)
            {
                p = star + 1;
                t = ++resume;
            }
            else
            {
                return false;
            }
        }

        while ((p < pattern.Length) && (pattern[p] == '*'))
        {
            p++;
        }

        return p == pattern.Length;
    }

    private void Add(string pattern, int group, int priority, int order)
    {
        var score = GetScore(pattern);
        if (score == ExactScore)
        {
            exact.TryAdd(pattern, new AttributeRank(group, priority, false));
            return;
        }

        var (prefix, local) = Split(pattern);
        wildcards.Add(new WildcardRule(prefix, local, new AttributeRank(group, priority, !local.AsSpan().ContainsAnyExcept('*')), score, order));
    }

    private AttributeRank Match(string name)
    {
        if (exact.TryGetValue(name, out var rank))
        {
            return rank;
        }

        var (prefix, local) = Split(name);
        foreach (var rule in wildcards)
        {
            if (((rule.Prefix is null) != (prefix is null)) ||
                ((rule.Prefix is not null) && !IsGlobMatch(rule.Prefix, prefix)) ||
                !IsGlobMatch(rule.Local, local))
            {
                continue;
            }

            return rule.Rank;
        }

        return new AttributeRank(GroupCount, 0, true);
    }

    private sealed record WildcardRule(string? Prefix, string Local, AttributeRank Rank, int Score, int Order);
}
