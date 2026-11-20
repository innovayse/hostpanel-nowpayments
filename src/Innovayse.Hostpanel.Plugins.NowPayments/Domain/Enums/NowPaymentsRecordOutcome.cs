namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

/// <summary>
/// What keeping a reported payment in the plugin store came to. Values start at 1.
/// </summary>
internal enum NowPaymentsRecordOutcome
{
    /// <summary>
    /// The payment was written: it was the first report of its order, or newer than the one kept.
    /// </summary>
    Written = 1,

    /// <summary>
    /// Nothing was written: the same report or a newer one is already kept.
    /// </summary>
    Unchanged = 2,

    /// <summary>
    /// Nothing was written because the plugin store holds the most keys it may; a key frees up when a kept payment
    /// expires.
    /// </summary>
    StoreFull = 3,
}
