using System.Collections.ObjectModel;

namespace UltimateManager.ViewModels;

/// <summary>
/// Shared in-memory editing session for dynamic records. It owns the baseline,
/// per-element unlock state and dirty comparison; persistence remains in the
/// feature-specific ViewModel.
/// </summary>
public sealed class RecordEditingSession
{
    private readonly Dictionary<Guid, string> _baseline = [];
    private readonly HashSet<Guid> _unlocked = [];

    public bool IsActive { get; private set; }
    public bool IsDirty { get; private set; }
    public IReadOnlyDictionary<Guid, string> Baseline =>
        new ReadOnlyDictionary<Guid, string>(_baseline);
    public IReadOnlySet<Guid> UnlockedElementIds => _unlocked;

    public void Begin(IEnumerable<KeyValuePair<Guid, string>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var snapshot = values.ToArray();
        if (snapshot.Any(pair => pair.Key == Guid.Empty))
            throw new ArgumentException("Editing element IDs cannot be empty.", nameof(values));
        if (snapshot.Select(pair => pair.Key).Distinct().Count() != snapshot.Length)
            throw new ArgumentException("Editing element IDs must be unique.", nameof(values));

        _baseline.Clear();
        foreach (var pair in snapshot)
            _baseline.Add(pair.Key, pair.Value ?? string.Empty);
        _unlocked.Clear();
        IsActive = true;
        IsDirty = false;
    }

    public bool SetUnlocked(Guid elementId, bool unlocked)
    {
        if (!IsActive) throw new InvalidOperationException("No editing session is active.");
        if (elementId == Guid.Empty)
            throw new ArgumentException("An editing element must have a stable ID.", nameof(elementId));
        return unlocked ? _unlocked.Add(elementId) : _unlocked.Remove(elementId);
    }

    /// <summary>
    /// Applies one lock transition to a block and all of its fields atomically.
    /// </summary>
    public void SetGroupUnlocked(Guid groupId, IEnumerable<Guid> fieldIds, bool unlocked)
    {
        if (!IsActive) throw new InvalidOperationException("No editing session is active.");
        if (groupId == Guid.Empty) throw new ArgumentException("A group must have a stable ID.", nameof(groupId));
        ArgumentNullException.ThrowIfNull(fieldIds);
        var ids = fieldIds.ToArray();
        if (ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("Group field IDs must be non-empty and unique.", nameof(fieldIds));
        SetUnlocked(groupId, unlocked);
        foreach (var id in ids) SetUnlocked(id, unlocked);
    }

    /// <summary>Restores baseline values by stable ID without ending the session.</summary>
    public void RestoreValues(Action<Guid, string> restore)
    {
        ArgumentNullException.ThrowIfNull(restore);
        if (!IsActive) throw new InvalidOperationException("No editing session is active.");
        foreach (var pair in _baseline) restore(pair.Key, pair.Value);
        IsDirty = false;
    }

    public void SetUnlocked(IEnumerable<Guid> elementIds, bool unlocked)
    {
        if (!IsActive) throw new InvalidOperationException("No editing session is active.");
        ArgumentNullException.ThrowIfNull(elementIds);
        var ids = elementIds.ToArray();
        if (ids.Any(id => id == Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("Element IDs must be non-empty and unique.", nameof(elementIds));
        foreach (var id in ids) SetUnlocked(id, unlocked);
    }

    public bool IsUnlocked(Guid elementId) => _unlocked.Contains(elementId);

    public bool RefreshDirty(IEnumerable<KeyValuePair<Guid, string>> currentValues)
    {
        ArgumentNullException.ThrowIfNull(currentValues);
        var snapshot = currentValues.ToArray();
        if (snapshot.Any(pair => pair.Key == Guid.Empty))
            throw new ArgumentException("Editing element IDs cannot be empty.", nameof(currentValues));
        if (snapshot.Select(pair => pair.Key).Distinct().Count() != snapshot.Length)
            throw new ArgumentException("Editing element IDs must be unique.", nameof(currentValues));

        var current = snapshot.ToDictionary(pair => pair.Key, pair => pair.Value ?? string.Empty);
        IsDirty = _baseline.Count != current.Count ||
            _baseline.Any(pair => !current.TryGetValue(pair.Key, out var value) ||
                !string.Equals(pair.Value, value, StringComparison.Ordinal));
        return IsDirty;
    }

    public IReadOnlyDictionary<Guid, string> GetValuesToRestore() =>
        new ReadOnlyDictionary<Guid, string>(new Dictionary<Guid, string>(_baseline));

    public void Complete()
    {
        _baseline.Clear();
        _unlocked.Clear();
        IsActive = false;
        IsDirty = false;
    }
}
