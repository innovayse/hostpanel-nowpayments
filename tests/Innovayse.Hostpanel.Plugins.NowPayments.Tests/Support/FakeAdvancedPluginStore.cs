using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// A stand-in for a host store with the optional capabilities: it keeps the time to live of every value written, so a
/// test can tell a kept value from an expiring one, and it writes a missing key in one atomic step.
/// </summary>
internal sealed class FakeAdvancedPluginStore : FakePluginStore, IPluginStoreAdvanced
{
    /// <summary>
    /// The time to live of the keys written with one, by key; a key written without one is absent.
    /// </summary>
    private readonly Dictionary<string, TimeSpan> _timesToLive = new();

    /// <summary>
    /// Gets the time to live of the keys written with one, by key.
    /// </summary>
    public IReadOnlyDictionary<string, TimeSpan> TimesToLive => _timesToLive;

    /// <summary>
    /// Gets how many times a conditional write was attempted.
    /// </summary>
    public int ConditionalWrites { get; private set; }

    /// <summary>
    /// Lets time pass the way the host's store does: every key whose time to live is not longer than the time that
    /// passed is gone, and a key written without one stays.
    /// </summary>
    /// <param name="elapsed">The time that passed.</param>
    public void Elapse(TimeSpan elapsed)
    {
        foreach (var key in _timesToLive.Where(pair => pair.Value <= elapsed).Select(pair => pair.Key).ToList())
        {
            _values.Remove(key);
            _timesToLive.Remove(key);
        }
    }

    /// <inheritdoc/>
    public Task SetAsync(string key, string value, TimeSpan timeToLive, CancellationToken ct)
    {
        ThrowWhenFull(key);
        _values[key] = value;
        _timesToLive[key] = timeToLive;
        Writes++;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> ListKeysAsync(string prefix, int limit, CancellationToken ct)
    {
        IReadOnlyList<string> keys = _values.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .Take(limit)
            .ToList();
        return Task.FromResult(keys);
    }

    /// <inheritdoc/>
    public Task<bool> SetIfAbsentAsync(string key, string value, TimeSpan? timeToLive, CancellationToken ct)
    {
        ConditionalWrites++;
        if (_values.ContainsKey(key))
        {
            return Task.FromResult(false);
        }

        ThrowWhenFull(key);
        _values.Add(key, value);
        if (timeToLive is { } lifetime)
        {
            _timesToLive[key] = lifetime;
        }

        Writes++;
        return Task.FromResult(true);
    }
}
