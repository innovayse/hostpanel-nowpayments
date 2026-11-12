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

    /// <inheritdoc/>
    public Task SetAsync(string key, string value, TimeSpan timeToLive, CancellationToken ct)
    {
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
        if (!_values.TryAdd(key, value))
        {
            return Task.FromResult(false);
        }

        if (timeToLive is { } lifetime)
        {
            _timesToLive[key] = lifetime;
        }

        Writes++;
        return Task.FromResult(true);
    }
}
