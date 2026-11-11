namespace Innovayse.Hostpanel.Plugins.NowPayments.Application.Exceptions;

/// <summary>The names of the calls this plugin makes to NOWPayments, as they appear in a failure message and a log line.</summary>
internal static class NowPaymentsOperations
{
    /// <summary>Creating an invoice.</summary>
    public const string CreateInvoice = "create invoice";

    /// <summary>Reading a payment.</summary>
    public const string GetPayment = "get payment";

    /// <summary>Checking that the API key is accepted.</summary>
    public const string CheckApiKey = "check api key";
}
