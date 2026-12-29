namespace QscDsps.Registries;

/// <summary>In-process registry mapping logic trigger ids to their named-control tag, plus a reverse index for AutoPoll dispatch.</summary>
internal sealed class LogicTriggerRegistry
{
    private readonly Dictionary<string, string> _tags = [];
    private readonly Dictionary<string, string> _tagIndex = [];

    /// <summary>
    /// Registers (or replaces) a trigger's tag name. A prior registration for the same id is replaced.
    /// </summary>
    /// <param name="id">The trigger's unique framework id.</param>
    /// <param name="tagName">The named control tag.</param>
    /// <returns>true if this replaced a prior registration for the same id.</returns>
    public bool AddOrReplace(string id, string tagName)
    {
        var replaced = _tags.Remove(id, out var priorTag);
        if (replaced)
        {
            _tagIndex.Remove(priorTag!);
        }

        _tags[id] = tagName;
        _tagIndex[tagName] = id;
        return replaced;
    }

    /// <summary>Attempts to look up a trigger's tag name by id.</summary>
    /// <param name="id">The trigger id.</param>
    /// <param name="tagName">The tag name, when found.</param>
    /// <returns>true if the id is registered.</returns>
    public bool TryGetTag(string id, out string? tagName) => _tags.TryGetValue(id, out tagName);

    /// <summary>Attempts to resolve a named-control tag back to its trigger id.</summary>
    /// <param name="tag">The named control tag.</param>
    /// <param name="id">The trigger id, when found.</param>
    /// <returns>true if the tag is registered.</returns>
    public bool TryResolveTag(string tag, out string? id) => _tagIndex.TryGetValue(tag, out id);

    /// <summary>Enumerates every registered named-control tag.</summary>
    public IEnumerable<string> AllTags => _tags.Values;
}
