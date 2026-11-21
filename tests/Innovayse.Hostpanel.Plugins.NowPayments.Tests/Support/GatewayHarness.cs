using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.NowPayments.Application;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// A gateway wired to the fake NOWPayments and a fake plugin store with sandbox settings, ready for one test.
/// </summary>
internal sealed class GatewayHarness
{
    /// <summary>
    /// The API key every harness is configured with; tests assert it never leaks.
    /// </summary>
    public const string ApiKey = "test-api-key-VALUE";

    /// <summary>
    /// The IPN secret every harness is configured with.
    /// </summary>
    public const string IpnSecret = "test-ipn-secret-VALUE";

    /// <summary>
    /// Initializes the harness.
    /// </summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    /// <param name="time">The clock the request timeouts run on; the system clock when omitted.</param>
    /// <param name="store">The plugin store the gateway keeps payments in; a plain in-memory one when omitted.</param>
    public GatewayHarness(
        IReadOnlyDictionary<string, string?>? overrides = null,
        TimeProvider? time = null,
        FakePluginStore? store = null)
    {
        Store = store ?? new FakePluginStore();
        var settings = new Dictionary<string, string?>
        {
            [Key(NowPaymentsConfigKeys.ApiKey)] = ApiKey,
            [Key(NowPaymentsConfigKeys.IpnSecret)] = IpnSecret,
            [Key(NowPaymentsConfigKeys.Sandbox)] = "true",
            [Key(NowPaymentsConfigKeys.Currency)] = "USD",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Gateway = new NowPaymentsPaymentGateway(
            configuration, Logger, new HttpClient(Handler), Store, time ?? TimeProvider.System);
    }

    /// <summary>
    /// Gets the fake NOWPayments the gateway talks to.
    /// </summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>
    /// Gets the plugin store the gateway keeps payments in.
    /// </summary>
    public FakePluginStore Store { get; }

    /// <summary>
    /// Gets the logger the gateway writes to, which keeps every entry for assertions.
    /// </summary>
    public CapturingLogger<NowPaymentsPaymentGateway> Logger { get; } = new();

    /// <summary>
    /// Gets the gateway under test.
    /// </summary>
    public NowPaymentsPaymentGateway Gateway { get; }

    /// <summary>
    /// Builds the callback call the host would forward, carrying the harness store.
    /// </summary>
    /// <param name="body">The raw body.</param>
    /// <param name="signature">The value of the signature header, or <see langword="null"/> to send none.</param>
    /// <param name="area">The area the call is made through.</param>
    /// <param name="route">The declared route that matched.</param>
    /// <param name="host">The host API the call carries; a host that refuses every member when omitted.</param>
    /// <returns>The call.</returns>
    public PluginCall CallWith(
        string body,
        string? signature,
        PluginArea area = PluginArea.Callback,
        string route = "/webhook",
        IPluginHostApi? host = null)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Content-Type"] = ["application/json"],
        };
        if (signature is not null)
        {
            headers["X-Nowpayments-Sig"] = [signature];
        }

        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host ?? new FakePluginHost(),
            Store = Store,
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }

    /// <summary>
    /// Delivers a notification signed with the harness IPN secret.
    /// </summary>
    /// <param name="body">The raw body, a flat JSON object.</param>
    /// <param name="host">The host API the call carries; a host that refuses every member when omitted.</param>
    /// <returns>The reply.</returns>
    public Task<PluginReply> DeliverSignedAsync(string body, IPluginHostApi? host = null)
    {
        var call = CallWith(body, NowPaymentsSamples.Sign(body, IpnSecret), host: host);
        return Gateway.HandleAsync(call, CancellationToken.None);
    }

    /// <summary>
    /// Builds the full configuration key of a setting, the way the SDK base class reads it.
    /// </summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{NowPaymentsPaymentGateway.PluginId}:{name}";
    }
}
