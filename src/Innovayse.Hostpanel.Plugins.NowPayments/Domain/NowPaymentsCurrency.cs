namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>
/// One fiat currency an invoice can be priced in.
/// </summary>
/// <param name="Alpha">
/// The upper-case alphabetic ISO 4217 code, for example <c>USD</c>; NOWPayments takes it in lower case.
/// </param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>840</c>.</param>
internal sealed record NowPaymentsCurrency(string Alpha, string Numeric);
