using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.NowPayments.Tests.Support;

/// <summary>
/// Synthetic NOWPayments payloads and a signer written independently of the plugin's own, so the tests do not check
/// the plugin against itself.
/// </summary>
internal static class NowPaymentsSamples
{
    /// <summary>
    /// The order number every sample payment belongs to.
    /// </summary>
    public const string OrderId = "INV-1001";

    /// <summary>
    /// The payment id every sample notification carries.
    /// </summary>
    public const string PaymentId = "5077125051";

    /// <summary>
    /// The sandbox invoice page NOWPayments answers with.
    /// </summary>
    public const string InvoiceUrl = "https://sandbox.nowpayments.io/payment/?iid=4522625843";

    /// <summary>
    /// The live invoice page NOWPayments answers with.
    /// </summary>
    public const string LiveInvoiceUrl = "https://nowpayments.io/payment/?iid=4522625843";

    /// <summary>
    /// The time of the first sample report.
    /// </summary>
    public const string FirstTime = "2026-01-01T12:00:00.000Z";

    /// <summary>
    /// The time of a report later than <see cref="FirstTime"/>.
    /// </summary>
    public const string LaterTime = "2026-01-01T12:30:00.000Z";

    /// <summary>
    /// The time of a report earlier than <see cref="FirstTime"/>.
    /// </summary>
    public const string EarlierTime = "2026-01-01T11:00:00.000Z";

    /// <summary>
    /// The answer to a create-invoice call in the sandbox.
    /// </summary>
    public const string Invoice = """
        {"id":"4522625843","order_id":"INV-1001","price_amount":"10.5","price_currency":"usd",
        "invoice_url":"https://sandbox.nowpayments.io/payment/?iid=4522625843","created_at":"2026-01-01T12:00:00.000Z"}
        """;

    /// <summary>
    /// The answer to a create-invoice call in the live environment.
    /// </summary>
    public const string LiveInvoice = """
        {"id":"4522625843","order_id":"INV-1001","price_amount":"10.5","price_currency":"usd",
        "invoice_url":"https://nowpayments.io/payment/?iid=4522625843","created_at":"2026-01-01T12:00:00.000Z"}
        """;

    /// <summary>
    /// Writes a payment body as NOWPayments sends it, with the keys deliberately out of order and spaced.
    /// </summary>
    /// <param name="status">The payment status word.</param>
    /// <param name="updatedAt">The update time.</param>
    /// <param name="orderId">The order number.</param>
    /// <param name="priceAmount">The invoiced amount, as JSON number text.</param>
    /// <param name="priceCurrency">The invoiced currency, in lower case.</param>
    /// <returns>The JSON text.</returns>
    public static string Payment(
        string status,
        string updatedAt = FirstTime,
        string orderId = OrderId,
        string priceAmount = "10.5",
        string priceCurrency = "usd")
    {
        return "{ \"payment_status\" : \"" + status + "\", \"payment_id\":" + PaymentId
            + ",\"price_currency\":\"" + priceCurrency + "\",\"price_amount\":" + priceAmount
            + ",\"order_id\":\"" + orderId + "\",\"pay_currency\":\"btc\",\"actually_paid\":0.0002,"
            + "\"updated_at\":\"" + updatedAt + "\",\"created_at\":\"" + FirstTime + "\",\"outcome_amount\":1131.78}";
    }

    /// <summary>
    /// Writes the body NOWPayments answers a refused call with.
    /// </summary>
    /// <param name="code">The error code.</param>
    /// <param name="message">The free text of the error, which the plugin must never repeat.</param>
    /// <returns>The JSON text.</returns>
    public static string Error(string code, string message = "refused")
    {
        return "{\"status\":false,\"code\":\"" + code + "\",\"message\":\"" + message + "\"}";
    }

    /// <summary>
    /// Signs a flat JSON object the way NOWPayments documents it: the keys sorted, the values written compactly, HMAC
    /// SHA-512 in lower-case hex. Only for flat bodies whose number text is already in JavaScript form.
    /// </summary>
    /// <param name="body">The flat JSON object.</param>
    /// <param name="secret">The IPN secret.</param>
    /// <returns>The signature.</returns>
    public static string Sign(string body, string secret)
    {
        using var document = JsonDocument.Parse(body);
        var members = document.RootElement.EnumerateObject()
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => JsonSerializer.Serialize(property.Name) + ":" + property.Value.GetRawText());
        var sorted = "{" + string.Join(",", members) + "}";
        return HmacHex(sorted, secret);
    }

    /// <summary>
    /// Computes the lower-case hex HMAC SHA-512 of a text.
    /// </summary>
    /// <param name="text">The text to sign.</param>
    /// <param name="secret">The key.</param>
    /// <returns>The hex digest.</returns>
    public static string HmacHex(string text, string secret)
    {
        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLower(CultureInfo.InvariantCulture);
    }
}
