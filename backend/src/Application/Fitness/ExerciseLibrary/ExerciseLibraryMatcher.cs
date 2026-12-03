namespace LifeFitAI.Application.Fitness.ExerciseLibrary;

public enum MatchKind
{
    Insert = 0,
    Skip = 1,
    Ambiguous = 2,
}

public sealed record MatchOutcome(MatchKind Kind, string Reason, IReadOnlyList<ExerciseMatchRef> Matches)
{
    public static readonly MatchOutcome Insert = new(MatchKind.Insert, "No existing exercise matches.", []);
}

/// <summary>
/// Strict, read-only duplicate detection. Tiers run in order and stop at the first tier that finds any candidate:
/// slug, normalized name, alias or name variants, token-set equality, a small curated synonym list, and finally generic names.
/// One candidate means skip. Two or more means ambiguous. No candidate means insert.
/// </summary>
public sealed class ExerciseLibraryMatcher
{
    private static readonly string[][] SynonymGroups =
    [
        ["push up", "pushup"],
        ["pull up", "pullup"],
        ["chin up", "chinup"],
        ["bent over row", "bent over barbell row"],
        ["romanian deadlift", "rdl"],
    ];

    private static readonly IReadOnlyList<HashSet<string>> Synonyms = SynonymGroups
        .Select(group => group.Select(ExerciseNameNormalizer.MatchKey).ToHashSet(StringComparer.Ordinal))
        .ToArray();

    private readonly List<Indexed> _entries = [];

    public ExerciseLibraryMatcher(IEnumerable<CatalogueEntry> existing)
    {
        foreach (var entry in existing)
        {
            _entries.Add(Indexed.From(entry, existing: true));
        }
    }

    /// <summary>Remember a row that this run will insert, so a repeated record in the same file is skipped.</summary>
    public void Register(CatalogueEntry entry) => _entries.Add(Indexed.From(entry, existing: false));

    public MatchOutcome Classify(string name, string slug, IReadOnlyList<string> aliases)
    {
        var slugKey = ExerciseNameNormalizer.Slugify(slug);
        var found = Decide(_entries.Where(entry => entry.SlugKey is not null && entry.SlugKey == slugKey), "Slug");
        if (found is not null)
        {
            return found;
        }

        var nameKey = ExerciseNameNormalizer.MatchKey(name);
        found = Decide(_entries.Where(entry => entry.NameKey == nameKey), "Name");
        if (found is not null)
        {
            return found;
        }

        var incomingKeys = ExerciseNameNormalizer.Variants(name)
            .Concat(aliases.SelectMany(ExerciseNameNormalizer.Variants))
            .ToHashSet(StringComparer.Ordinal);
        found = Decide(_entries.Where(entry => entry.Keys.Overlaps(incomingKeys)), "Alias");
        if (found is not null)
        {
            return found;
        }

        var incomingSets = incomingKeys.Select(ExerciseNameNormalizer.TokenSetKey).ToHashSet(StringComparer.Ordinal);
        found = Decide(_entries.Where(entry => entry.TokenSets.Overlaps(incomingSets)), "Token set");
        if (found is not null)
        {
            return found;
        }

        var synonymKeys = Synonyms.Where(group => group.Overlaps(incomingKeys)).SelectMany(group => group).ToHashSet(StringComparer.Ordinal);
        if (synonymKeys.Count > 0)
        {
            found = Decide(_entries.Where(entry => entry.Keys.Overlaps(synonymKeys)), "Known synonym");
            if (found is not null)
            {
                return found;
            }
        }

        return GenericName(nameKey) ?? MatchOutcome.Insert;
    }

    private MatchOutcome? GenericName(string nameKey)
    {
        var tokens = nameKey.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        if (tokens.Count is 0 or > 2)
        {
            return null;
        }

        var broader = _entries
            .Where(entry => entry.Existing && entry.NameTokens.Any(set => set.Count > tokens.Count && set.IsSupersetOf(tokens)))
            .ToArray();
        return broader.Length < 2
            ? null
            : new MatchOutcome(MatchKind.Ambiguous, "The name is generic and could refer to several existing exercises.", broader.Select(entry => entry.Ref()).ToArray());
    }

    private static MatchOutcome? Decide(IEnumerable<Indexed> candidates, string by)
    {
        var distinct = candidates.DistinctBy(entry => entry.Entry.Id).ToArray();
        return distinct.Length switch
        {
            0 => null,
            1 => new MatchOutcome(MatchKind.Skip, by, [distinct[0].Ref()]),
            _ => new MatchOutcome(MatchKind.Ambiguous, $"Several existing exercises match by {by.ToLowerInvariant()}.", distinct.Select(entry => entry.Ref()).ToArray()),
        };
    }

    private sealed class Indexed
    {
        private Indexed(CatalogueEntry entry, bool existing)
        {
            Entry = entry;
            Existing = existing;
            NameKey = ExerciseNameNormalizer.MatchKey(entry.Name);
            SlugKey = string.IsNullOrWhiteSpace(entry.Slug) ? null : ExerciseNameNormalizer.Slugify(entry.Slug);
            Keys = ExerciseNameNormalizer.Variants(entry.Name)
                .Concat(entry.Aliases.SelectMany(ExerciseNameNormalizer.Variants))
                .ToHashSet(StringComparer.Ordinal);
            TokenSets = Keys.Select(ExerciseNameNormalizer.TokenSetKey).ToHashSet(StringComparer.Ordinal);
            NameTokens = ExerciseNameNormalizer.Variants(entry.Name)
                .Select(key => key.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal))
                .ToArray();
        }

        public CatalogueEntry Entry { get; }

        public bool Existing { get; }

        public string NameKey { get; }

        public string? SlugKey { get; }

        public HashSet<string> Keys { get; }

        public HashSet<string> TokenSets { get; }

        public IReadOnlyList<HashSet<string>> NameTokens { get; }

        public static Indexed From(CatalogueEntry entry, bool existing) => new(entry, existing);

        public ExerciseMatchRef Ref() =>
            Existing
                ? new ExerciseMatchRef(Entry.Id, Entry.Name, Entry.Scope)
                : new ExerciseMatchRef(null, Entry.Name, MatchScopes.ThisImport);
    }
}
