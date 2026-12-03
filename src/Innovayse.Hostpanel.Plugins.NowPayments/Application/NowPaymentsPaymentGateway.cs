using System.Globalization;
using System.Net;
using System.Text;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.NowPayments.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain;
using Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.NowPayments.Infrastructure.Webhooks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Application;

/// <summary>
/// NOWPayments crypto payment gateway plugin. A payment is a NOWPayments invoice: the payer is redirected to
/// NOWPayments' hosted invoice page and pays in the coin of their choice. NOWPayments reports every change of the
/// payment to the callback route declared in <c>plugin.json</c> (<see cref="IPluginEndpoints"/>); the plugin verifies
/// the HMAC SHA-512 signature of the notification, keeps the payment in the plugin store under the order number for
/// 30 days (a full store makes the plugin answer 503, so NOWPayments sends the notification again), and
/// the host's status poll reads it from there (a payment that has not finished is also asked about at NOWPayments, so
/// a lost notification does not strand it). The plugin does not refund: a crypto refund is a manual payout from the
/// merchant's wallet, so <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> refuses instead of
/// pretending. It does not implement <see cref="IPaymentCancelPlugin"/>: NOWPayments has no call that cancels an invoice. It
/// implements <see cref="IPluginStatus"/> so the admin's Test Connection makes a real authenticated call instead of a
/// status query that needs no key. The notification address is the host's callback base plus the route; a host that
/// does not state it yet gets an address built on the origin of the payer's return address, so its panel API must be
/// served from the same origin as the pages the payer returns to. A notification that was kept also asks the host to
/// read the order, when the host offers <see cref="IPluginHostPaymentApi"/>. Configured from the admin
/// Integrations page through the <c>integration:nowpayments:*</c> settings.
/// </summary>
public sealed class NowPaymentsPaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPluginEndpoints, IPluginStatus
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "nowpayments";

    /// <summary>
    /// The callback path declared in <c>plugin.json</c> under <c>api.callbacks</c>; the host serves it at
    /// <c>/api/plugins/nowpayments/callback/webhook</c>.
    /// </summary>
    public const string WebhookRoute = "/webhook";

    /// <summary>
    /// The currency used until an administrator picks another, so a fresh install charges nothing unexpected.
    /// </summary>
    private const string DefaultCurrency = "USD";

    /// <summary>
    /// What <see cref="CurrencyCode"/> answers while the currency setting names a currency the plugin does not price
    /// invoices in. The property cannot answer nothing, so this is a placeholder only: <see cref="AcceptsCurrency"/>
    /// answers false for every currency in that state, whatever the placeholder is.
    /// </summary>
    private const string NoCurrency = "";

    /// <summary>
    /// The media type of every notification answer: NOWPayments reads only the status.
    /// </summary>
    private const string TextPlain = "text/plain; charset=utf-8";

    /// <summary>
    /// The acknowledgement body of an accepted notification.
    /// </summary>
    private const string Acknowledged = "OK";

    /// <summary>
    /// The body of a notification that is not genuine; it names nothing about why, so it teaches a forger nothing.
    /// </summary>
    private const string Refused = "Invalid signature";

    /// <summary>
    /// The body answered when the plugin has no IPN secret and so can verify nothing.
    /// </summary>
    private const string NotConfigured = "IPN secret is not configured";

    /// <summary>
    /// The raw status reported for an order no notification has arrived for yet. It is a word the plugin chose itself,
    /// not a NOWPayments status: the other raw statuses are the names of the statuses that were read.
    /// </summary>
    private const string AwaitingNotification = "awaiting-notification";

    /// <summary>
    /// The raw status reported for a payment id NOWPayments does not know. It is a word the plugin chose itself, not a
    /// NOWPayments status: NOWPayments has no status for a payment it cannot find, only a 404, and the other raw
    /// statuses are the names of the statuses that were read.
    /// </summary>
    private const string NotFoundRawStatus = "not-found";

    /// <summary>
    /// The HTTP status the plugin answers for a call that is not its callback route.
    /// </summary>
    private const int NotFoundStatus = (int)HttpStatusCode.NotFound;

    /// <summary>
    /// The message of the refusal to refund.
    /// </summary>
    private const string RefundNotSupported =
        "NOWPayments payments are not refunded by this plugin: a crypto refund is a manual payout from the merchant's "
        + "wallet, made in the NOWPayments dashboard.";

    /// <summary>
    /// The HTTP status of an answer to an accepted, repeated or dropped notification.
    /// </summary>
    private const int OkStatus = (int)HttpStatusCode.OK;

    /// <summary>
    /// The HTTP status of an answer to a notification that cannot be trusted or verified.
    /// </summary>
    private const int BadRequestStatus = (int)HttpStatusCode.BadRequest;

    /// <summary>
    /// The HTTP status of an answer to a genuine notification that could not be kept for now. It is not a 2xx, so
    /// NOWPayments sends the notification again later, when the store has room.
    /// </summary>
    private const int ServiceUnavailableStatus = (int)HttpStatusCode.ServiceUnavailable;

    /// <summary>
    /// The body of the answer given while the plugin store is full; it names nothing but the retry.
    /// </summary>
    private const string StoreFull = "Try again later";

    /// <summary>
    /// The error code of the problem answered for a call that is not the declared callback route.
    /// </summary>
    private const string RouteNotFoundCode = "route_not_found";

    /// <summary>
    /// HTTP client used for every call to NOWPayments.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The clock the request timeout of every call runs on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Checks the signature of a notification.
    /// </summary>
    private readonly INowPaymentsIpnVerifier _verifier;

    /// <summary>
    /// Reads the payment out of a verified notification.
    /// </summary>
    private readonly INowPaymentsIpnParser _parser;

    /// <summary>
    /// The payments reported for the orders, kept in the plugin store.
    /// </summary>
    private readonly NowPaymentsPaymentLedger _ledger;

    /// <summary>
    /// Initializes the gateway; called by the plugin activator through its public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public NowPaymentsPaymentGateway(
        IConfiguration configuration,
        ILogger<NowPaymentsPaymentGateway> logger,
        IHttpClientFactory httpClientFactory,
        IPluginStore store)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), store, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and the clock its request timeouts run on.
    /// Internal on purpose, so the activator only ever sees the factory constructor (a bare <see cref="HttpClient"/> is
    /// not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for NOWPayments calls.</param>
    /// <param name="store">The plugin-wide store.</param>
    /// <param name="time">The clock the request timeout of every call runs on; tests drive it.</param>
    internal NowPaymentsPaymentGateway(
        IConfiguration configuration,
        ILogger<NowPaymentsPaymentGateway> logger,
        HttpClient httpClient,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _http = httpClient;
        _time = time;
        _ledger = new NowPaymentsPaymentLedger(store);

        // The entry point is the one place that composes the layers: the notification adapters are built here.
        _verifier = new NowPaymentsIpnVerifier();
        _parser = new NowPaymentsIpnParser();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Never throws, so the host can list gateways whatever is saved: a currency setting the plugin cannot price
    /// invoices in answers a placeholder, <see cref="AcceptsCurrency"/> refuses every currency, and
    /// <see cref="CreatePaymentAsync"/> refuses the payment with a message that names the setting.
    /// </remarks>
    public string CurrencyCode => ConfiguredCurrency()?.Numeric ?? NoCurrency;

    /// <inheritdoc/>
    /// <remarks>
    /// Only the one currency the setting names is accepted, unless the <c>accept_any_currency</c> setting is on: then every
    /// currency the plugin prices invoices in is accepted and an invoice is priced in its own currency. While the setting names a currency the plugin does not
    /// price invoices in, no currency is accepted, so the host does not offer the gateway for any invoice. Never
    /// throws.
    /// </remarks>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        if (ConfiguredCurrency() is not { } currency)
        {
            return false;
        }

        return currency.Numeric == currencyNumeric
            || (AcceptsAnyCurrency() && NowPaymentsCurrencies.FromNumeric(currencyNumeric) is not null);
    }

    /// <inheritdoc/>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // https only: the payer is sent back to this address, and for a host that states no callback base it also
        // names the panel NOWPayments reports to.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        if (!NowPaymentsOrderIds.IsValid(instruction.OrderNumber))
        {
            throw new ArgumentException(
                "The order number must be 1 to 150 ASCII letters, digits, dots, hyphens, underscores or colons.",
                nameof(instruction));
        }

        var mode = ConfiguredMode();
        var currency = InvoiceCurrency(instruction);
        var options = ConfiguredInvoiceOptions();
        var client = CreateClient(mode);
        await RefuseBelowMinimumAsync(client, instruction, currency, options, ct);
        var invoice = await client.CreateInvoiceAsync(
            instruction,
            currency,
            NowPaymentsCallbackUrls.For(instruction.CallbackBaseUrl, returnUri, PluginId, WebhookRoute),
            options,
            ct);

        // The payer is sent to whatever address NOWPayments names; only the invoice host of this environment may be
        // handed to the host.
        if (!NowPaymentsHosts.IsInvoiceUrl(invoice.Url, mode))
        {
            throw new NowPaymentsApiException(
                NowPaymentsOperation.CreateInvoice, NowPaymentsFailureKind.UnreadableAnswer);
        }

        return new PaymentSession(instruction.OrderNumber, invoice.Url);
    }

    /// <summary>
    /// Refuses an invoice that is below the smallest payment of the one coin the merchant allows, so the payer is not
    /// sent to a page that cannot take it. The check needs a fixed coin (<c>pay_currency</c>): with a free choice the
    /// minimum depends on the coin the payer picks later, which the plugin cannot know. The lookup is advisory: when
    /// NOWPayments cannot answer it, the invoice is created anyway, because NOWPayments checks the amount itself.
    /// </summary>
    /// <param name="client">The client for the current settings.</param>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="currency">The currency the invoice is priced in.</param>
    /// <param name="options">The invoice options; <see cref="NowPaymentsInvoiceOptions.PayCurrency"/> is the coin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the invoice is allowed to be created.</returns>
    /// <exception cref="InvalidOperationException">The amount is below the minimum of the coin.</exception>
    private async Task RefuseBelowMinimumAsync(
        INowPaymentsApi client,
        PaymentInstruction instruction,
        NowPaymentsCurrency currency,
        NowPaymentsInvoiceOptions options,
        CancellationToken ct)
    {
        if (options.PayCurrency is null)
        {
            return;
        }

        decimal? minimum;
        try
        {
            minimum = await client.GetMinimumAmountAsync(options.PayCurrency, currency, ct);
        }
        catch (NowPaymentsApiException ex)
        {
            Logger.LogWarning(
                "The minimum payment of {Coin} could not be read ({Kind}), so the amount of order {OrderId} was not "
                + "checked against it",
                options.PayCurrency,
                ex.Kind,
                instruction.OrderNumber);
            return;
        }

        if (minimum is { } floor && NowPaymentsCurrencies.ToAmount(instruction.AmountMinor, currency) < floor)
        {
            throw new InvalidOperationException(
                $"NOWPayments: the amount is below the smallest payment of '{options.PayCurrency}', which is "
                + $"{floor.ToString(CultureInfo.InvariantCulture)} {currency.Alpha}.");
        }
    }

    /// <summary>
    /// Finds the currency an invoice is priced in: the one the host states for it, which the plugin must accept, or the
    /// configured one when the host states none (an older host).
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <returns>The currency.</returns>
    /// <exception cref="ArgumentException">The host stated a currency the plugin does not accept.</exception>
    /// <exception cref="InvalidOperationException">
    /// The host stated none and the currency setting names one the plugin does not price invoices in.
    /// </exception>
    private NowPaymentsCurrency InvoiceCurrency(PaymentInstruction instruction)
    {
        if (instruction.Currency is null)
        {
            return RequireCurrency();
        }

        var accepted = AcceptsCurrency(instruction.Currency)
            ? NowPaymentsCurrencies.FromNumeric(instruction.Currency)
            : null;
        return accepted
            ?? throw new ArgumentException("The invoice currency is not one this plugin accepts.", nameof(instruction));
    }

    /// <summary>
    /// Reads the <c>accept_any_currency</c> setting without ever throwing, because the host asks about currencies while
    /// listing gateways: a value that is not <c>true</c> counts as off.
    /// </summary>
    /// <returns><see langword="true"/> when the setting is the word <c>true</c>.</returns>
    private bool AcceptsAnyCurrency()
    {
        return bool.TryParse(GetConfig(NowPaymentsConfigKeys.AcceptAnyCurrency)?.Trim(), out var flag) && flag;
    }

    /// <inheritdoc/>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        if (!NowPaymentsOrderIds.IsValid(gatewayOrderId))
        {
            throw new ArgumentException(
                "The gateway order id is not an order number this plugin created.", nameof(gatewayOrderId));
        }

        var payment = await _ledger.FindAsync(gatewayOrderId, ct);
        if (payment is null)
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, AwaitingNotification);
        }

        // A payment that can still move is asked about at NOWPayments, so a notification that never arrived does not
        // strand it.
        if (!payment.IsFinal)
        {
            try
            {
                var current = await CreateClient(ConfiguredMode()).GetPaymentAsync(payment.PaymentId, ct);
                if (current.OrderId == gatewayOrderId
                    && await _ledger.RecordAsync(current, ct) == NowPaymentsRecordOutcome.Written)
                {
                    payment = current;
                }
            }
            catch (NowPaymentsApiException ex) when (ex.Kind == NowPaymentsFailureKind.PaymentNotFound)
            {
                // NOWPayments names the payment id the plugin holds as unknown, so it is gone for good: declined, like
                // a session that never completed. Every other failure (an outage, a rate limit, a refused key) is
                // raised so the host asks again.
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, NotFoundRawStatus);
            }
        }

        return NowPaymentsPaymentStatusMapper.Map(payment);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The check behind the admin's Test Connection button. It makes a real authenticated call, so a wrong API key
    /// shows as not healthy. A missing API key or an unreadable setting is unavailable; an IPN secret that is not saved
    /// makes the plugin degraded, because payments can be started but never confirmed. The detail never carries a key
    /// or a vendor body.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        NowPaymentsMode mode;
        INowPaymentsApi client;
        try
        {
            mode = ConfiguredMode();
            client = CreateClient(mode);
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        try
        {
            await client.CheckApiKeyAsync(ct);
        }
        catch (NowPaymentsApiException ex) when (ex.Kind == NowPaymentsFailureKind.Refused)
        {
            // The probe carries nothing but the key, so a refusal of it is the key being refused.
            return new PluginStatusReport(
                PluginHealth.Unavailable, $"NOWPayments rejected the API key for the {mode} environment.");
        }
        catch (NowPaymentsApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"NOWPayments could not be asked: {ex.Message}");
        }

        return string.IsNullOrWhiteSpace(GetConfig(NowPaymentsConfigKeys.IpnSecret))
            ? new PluginStatusReport(
                PluginHealth.Degraded,
                "The API key works, but the IPN secret is not saved, so payments cannot be confirmed.")
            : new PluginStatusReport(
                PluginHealth.Healthy, $"NOWPayments accepted the API key for the {mode} environment.");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Always answers a faulted task holding a <see cref="NotSupportedException"/>, as the other payment plugins do: a
    /// crypto refund is a manual payout, never made by this plugin.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    public Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        return Task.FromException<string>(new NotSupportedException(RefundNotSupported));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Verifies the <c>x-nowpayments-sig</c> signature over the key-sorted body with the IPN secret, keeps the payment
    /// the body reports under its order number (a late report never replaces a newer one) and answers the plain text
    /// acknowledgement NOWPayments waits for: 200 for an accepted or repeated notification, 400 for one that is not
    /// genuine or when no IPN secret is saved. A verified body the plugin cannot tie to an order is acknowledged and
    /// dropped, as a non 2xx answer would only make NOWPayments send it again. A first or changed report also asks the
    /// host to read the order (<see cref="IPluginHostPaymentApi"/>); a repeat or a full store asks for nothing.
    /// </remarks>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || call.Route != WebhookRoute)
        {
            // The host only forwards declared callback routes; this guards a call made some other way.
            return PluginReply.Problem(NotFoundStatus, RouteNotFoundCode);
        }

        var secret = GetConfig(NowPaymentsConfigKeys.IpnSecret)?.Trim();
        if (string.IsNullOrEmpty(secret))
        {
            Logger.LogWarning(
                "A NOWPayments notification arrived but {Setting} is not set, so it cannot be verified",
                NowPaymentsConfigKeys.IpnSecret);
            return Text(BadRequestStatus, NotConfigured);
        }

        // The host caps the size of a callback body before it reaches the plugin, so the whole body is decoded and
        // verified in memory here without a limit of the plugin's own.
        var body = Encoding.UTF8.GetString(call.Body.Span);
        if (!_verifier.IsAuthentic(secret, HeaderValue(call.Headers, NowPaymentsHeaders.Signature), body))
        {
            Logger.LogWarning("A NOWPayments notification failed signature verification and was ignored");
            return Text(BadRequestStatus, Refused);
        }

        var payment = _parser.Parse(body);
        if (payment is null)
        {
            Logger.LogWarning("A verified NOWPayments notification could not be tied to an order and was dropped");
            return Text(OkStatus, Acknowledged);
        }

        switch (await _ledger.RecordAsync(payment, ct))
        {
            case NowPaymentsRecordOutcome.StoreFull:
                // Not acknowledged: NOWPayments sends the notification again, and by then a kept payment has expired.
                Logger.LogError(
                    "The plugin store is full, so NOWPayments payment {PaymentId} of order {OrderId} was not kept",
                    payment.PaymentId,
                    payment.OrderId);
                return Text(ServiceUnavailableStatus, StoreFull);
            case NowPaymentsRecordOutcome.Written:
                LogRecorded(payment);
                await RequestOrderReadAsync(call.Host, payment, ct);
                break;
            case NowPaymentsRecordOutcome.Unchanged:
                break;
            default:
                throw new InvalidOperationException("Unmapped record outcome.");
        }

        return Text(OkStatus, Acknowledged);
    }

    /// <summary>
    /// Tells the host that an order probably changed, so it reads the order now instead of at its next scheduled pass.
    /// It is a hint and never settles anything: the host asks <see cref="GetStatusAsync(string, CancellationToken)"/>
    /// and records what that answers. A host without <see cref="IPluginHostPaymentApi"/> is not asked, and a request
    /// that fails is logged and does not change the acknowledgement, because the payment is already kept and the host
    /// also reads pending orders on its own schedule.
    /// </summary>
    /// <param name="host">The host API of the call.</param>
    /// <param name="payment">The payment that was kept.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the request has been made or skipped.</returns>
    private async Task RequestOrderReadAsync(IPluginHostApi host, NowPaymentsPayment payment, CancellationToken ct)
    {
        if (host is not IPluginHostPaymentApi paymentHost)
        {
            return;
        }

        try
        {
            await paymentHost.RequestOrderReadAsync(payment.OrderId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Logger.LogWarning(
                ex,
                "The host could not be asked to read order {OrderId} after NOWPayments payment {PaymentId}",
                payment.OrderId,
                payment.PaymentId);
        }
    }

    /// <summary>
    /// Logs a payment that was kept. A partly paid payment is a warning, because it never becomes paid on its own: the
    /// payer sent less than the price and only the merchant can settle it in the NOWPayments dashboard.
    /// </summary>
    /// <param name="payment">The payment that was kept.</param>
    private void LogRecorded(NowPaymentsPayment payment)
    {
        if (payment.Status == NowPaymentsPaymentStatus.PartiallyPaid)
        {
            Logger.LogWarning(
                "NOWPayments payment {PaymentId} of order {OrderId} was only partly paid and stays unpaid until it is "
                + "settled in the NOWPayments dashboard",
                payment.PaymentId,
                payment.OrderId);
            return;
        }

        Logger.LogInformation(
            "NOWPayments payment {PaymentId} of order {OrderId} is {Status}",
            payment.PaymentId,
            payment.OrderId,
            payment.Status);
    }

    /// <summary>
    /// Finds the first value of a forwarded header, matching its name without regard to case.
    /// </summary>
    /// <param name="headers">The headers the host forwarded.</param>
    /// <param name="name">The header name.</param>
    /// <returns>The first value, or <see langword="null"/> when the header was not sent.</returns>
    private static string? HeaderValue(IReadOnlyDictionary<string, IReadOnlyList<string>> headers, string name)
    {
        foreach (var (key, values) in headers)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase) && values.Count > 0)
            {
                return values[0];
            }
        }

        return null;
    }

    /// <summary>
    /// Builds a plain text answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The text.</param>
    /// <returns>The raw reply.</returns>
    private static PluginReply Text(int status, string body)
    {
        return PluginReply.Raw(status, Encoding.UTF8.GetBytes(body), TextPlain);
    }

    /// <summary>
    /// Builds the low-level client for the plugin's current settings.
    /// </summary>
    /// <param name="mode">The environment to call, read once by the caller so the call and its checks agree.</param>
    /// <returns>A configured <see cref="INowPaymentsApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The API key setting is missing.</exception>
    private INowPaymentsApi CreateClient(NowPaymentsMode mode)
    {
        var options = new NowPaymentsClientOptions(mode, Require(NowPaymentsConfigKeys.ApiKey));
        return new NowPaymentsApiClient(_http, options, Logger, _time);
    }

    /// <summary>
    /// Reads the <c>sandbox</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real
    /// coins.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than <c>true</c> or <c>false</c>.
    /// </exception>
    private NowPaymentsMode ConfiguredMode()
    {
        return ConfiguredFlag(NowPaymentsConfigKeys.Sandbox, true) ? NowPaymentsMode.Sandbox : NowPaymentsMode.Live;
    }

    /// <summary>
    /// Reads a <c>true</c> or <c>false</c> setting.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <param name="whenEmpty">What an empty or missing setting means.</param>
    /// <returns>The value of the setting, or <paramref name="whenEmpty"/> when it is empty.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than <c>true</c> or <c>false</c>.
    /// </exception>
    private bool ConfiguredFlag(string key, bool whenEmpty)
    {
        var raw = GetConfig(key)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return whenEmpty;
        }

        return bool.TryParse(raw, out var flag)
            ? flag
            : throw new InvalidOperationException($"NOWPayments: the '{key}' setting must be 'true' or 'false'.");
    }

    /// <summary>
    /// Reads the settings that shape every invoice: the fixed rate, the fees paid by the payer and the one coin the
    /// payer may use.
    /// </summary>
    /// <returns>The options; the defaults leave every one of them to NOWPayments.</returns>
    /// <exception cref="InvalidOperationException">
    /// A flag is not <c>true</c> or <c>false</c>, or the coin is not written
    /// as NOWPayments writes a coin code.
    /// </exception>
    private NowPaymentsInvoiceOptions ConfiguredInvoiceOptions()
    {
        var coin = GetConfig(NowPaymentsConfigKeys.PayCurrency)?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(coin))
        {
            coin = null;
        }
        else if (!NowPaymentsInvoiceOptions.IsPayCurrencyCode(coin))
        {
            throw new InvalidOperationException(
                $"NOWPayments: the '{NowPaymentsConfigKeys.PayCurrency}' setting must be a coin code such as 'btc'.");
        }

        return new NowPaymentsInvoiceOptions(
            ConfiguredFlag(NowPaymentsConfigKeys.FixedRate, false),
            ConfiguredFlag(NowPaymentsConfigKeys.FeePaidByUser, false),
            coin);
    }

    /// <summary>
    /// Reads the <c>currency</c> setting, defaulting to US dollars.
    /// </summary>
    /// <returns>The alphabetic currency code, as saved or the default.</returns>
    private string ConfiguredCurrencyCode()
    {
        var raw = GetConfig(NowPaymentsConfigKeys.Currency);
        return string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
    }

    /// <summary>
    /// Finds the currency the <c>currency</c> setting names.
    /// </summary>
    /// <returns>
    /// The currency, or <see langword="null"/> when the setting names one the plugin does not price invoices in.
    /// </returns>
    private NowPaymentsCurrency? ConfiguredCurrency()
    {
        return NowPaymentsCurrencies.FromAlpha(ConfiguredCurrencyCode());
    }

    /// <summary>
    /// Reads the <c>currency</c> setting for a payment, which cannot be started without a currency the plugin prices
    /// invoices in.
    /// </summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency the plugin does not price invoices in.
    /// </exception>
    private NowPaymentsCurrency RequireCurrency()
    {
        return ConfiguredCurrency()
            ?? throw new InvalidOperationException(
                $"NOWPayments: '{ConfiguredCurrencyCode()}' is not a currency this plugin prices invoices in.");
    }

    /// <summary>
    /// Reads a required setting, throwing when it is not configured.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting's value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or empty.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"NOWPayments: '{key}' setting is required.")
            : value.Trim();
    }
}
