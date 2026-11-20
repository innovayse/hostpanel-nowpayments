using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// A stand-in for the host's plugin store: it keeps values in memory and counts the writes, so a test can tell a
/// recorded event from a repeated one. It can be given a key limit, as the host's store has one.
/// </summary>
internal class FakePluginStore : IPluginStore
{
    /// <summary>
    /// The values written so far, by key.
    /// </summary>
    protected readonly Dictionary<string, string> _values = new();

    /// <summary>
    /// Gets the values written so far, by key.
    /// </summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>
    /// Gets how many times a value was written.
    /// </summary>
    public int Writes { get; protected set; }

    /// <summary>
    /// Gets or sets the most keys the store holds, or <see langword="null"/> for no limit. A write of a new key past it
    /// throws <see cref="PluginStoreQuotaException"/>, as the host's store does.
    /// </summary>
    public int? KeyLimit { get; set; }

    /// <inheritdoc/>
    public Task<string?> GetAsync(string key, CancellationToken ct)
    {
        return Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);
    }

    /// <inheritdoc/>
    public Task SetAsync(string key, string value, CancellationToken ct)
    {
        ThrowWhenFull(key);
        _values[key] = value;
        Writes++;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> RemoveAsync(string key, CancellationToken ct)
    {
        return Task.FromResult(_values.Remove(key));
    }

    /// <summary>
    /// Refuses a new key when the store already holds the most keys it may.
    /// </summary>
    /// <param name="key">The key about to be written.</param>
    /// <exception cref="PluginStoreQuotaException">The key is new and the limit is reached.</exception>
    protected void ThrowWhenFull(string key)
    {
        if (KeyLimit is { } limit && !_values.ContainsKey(key) && _values.Count >= limit)
        {
            throw new PluginStoreQuotaException();
        }
    }
}
