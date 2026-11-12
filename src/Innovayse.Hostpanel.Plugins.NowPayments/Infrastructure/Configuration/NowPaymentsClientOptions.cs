using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;

/// <summary>
/// The environment and the API key a <see cref="NowPaymentsApiClient"/> calls NOWPayments with.
/// </summary>
internal sealed class NowPaymentsClientOptions
{
    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="mode">Which NOWPayments environment to call.</param>
    /// <param name="apiKey">The API key of the account.</param>
    /// <exception cref="ArgumentException"><paramref name="apiKey"/> is empty.</exception>
    public NowPaymentsClientOptions(NowPaymentsMode mode, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        Mode = mode;
        ApiKey = apiKey;
    }

    /// <summary>
    /// Gets which NOWPayments environment to call.
    /// </summary>
    public NowPaymentsMode Mode { get; }

    /// <summary>
    /// Gets the API key; never written to a log or an exception message.
    /// </summary>
    public string ApiKey { get; }

    /// <summary>
    /// Describes the options without the key, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"NowPaymentsClientOptions {{ Mode = {Mode}, ApiKey = *** }}";
    }
}
