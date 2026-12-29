namespace QscDsps.Registries;

/// <summary>In-process registry mapping preset ids to their snapshot bank name and index.</summary>
internal sealed class AudioPresetRegistry
{
    private readonly Dictionary<string, (string Bank, int Index)> _presets = [];

    /// <summary>Registers (or replaces) a preset.</summary>
    /// <param name="id">The preset's unique framework id.</param>
    /// <param name="bank">The snapshot bank's Code Name.</param>
    /// <param name="index">The snapshot index within the bank.</param>
    public void Add(string id, string bank, int index) => _presets[id] = (bank, index);

    /// <summary>Attempts to look up a preset's bank and index by id.</summary>
    /// <param name="id">The preset id.</param>
    /// <param name="bank">The snapshot bank name, when found.</param>
    /// <param name="index">The snapshot index, when found.</param>
    /// <returns>true if the id is registered.</returns>
    public bool TryGet(string id, out string? bank, out int index)
    {
        if (_presets.TryGetValue(id, out var entry))
        {
            bank = entry.Bank;
            index = entry.Index;
            return true;
        }

        bank = null;
        index = 0;
        return false;
    }

    /// <summary>Gets the ids of all registered presets.</summary>
    public IEnumerable<string> Ids => _presets.Keys;
}
