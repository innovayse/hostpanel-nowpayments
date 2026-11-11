namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain;

/// <summary>An invoice as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The NOWPayments invoice id, or <see langword="null"/> when NOWPayments gave none.</param>
/// <param name="Url">The hosted page the payer is sent to, or <see langword="null"/> when NOWPayments named none.</param>
internal sealed record NowPaymentsInvoice(string? Id, string? Url);
