namespace Innovayse.Hostpanel.Plugins.NowPayments.Domain.Enums;

/// <summary>
/// The ways NOWPayments' documentation describes turning a notification body into the text that is signed. Both are
/// checked; a notification is genuine when its signature matches either. Values start at 1.
/// </summary>
internal enum NowPaymentsSigningScheme
{
    /// <summary>
    /// The IPN documentation's sample, <c>JSON.stringify(params, Object.keys(params).sort())</c>: the top-level keys sorted,
    /// and that key list used as a whitelist at every depth, so a nested object keeps only the properties whose names are
    /// also top-level keys, in sorted order. Arrays keep their elements and their order.
    /// </summary>
    TopLevelKeyList = 1,

    /// <summary>
    /// A recursive <c>sortObject</c> that rebuilds every value that is an object or an array by assigning its keys in sorted
    /// order. An array therefore becomes an object keyed by its indexes, and integer-like keys are written first in numeric
    /// order, as JavaScript orders object keys.
    /// </summary>
    SortedObjects = 2,
}
